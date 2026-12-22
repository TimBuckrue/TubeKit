"""Draws callouts on a picture for TubeKit 4 Weenies: numbered badges, boxes, arrows, a crop, and a dimming of
everything outside one box. The spec is data, so a picture that is taken again gets the same callouts again.

    python tools\\docs\\annotate.py <picture> <spec.json> <out.png|out.jpg> [--sidecar <capture.json>]
    python tools\\docs\\annotate.py --placeholder <shot id> <out.png> [--size 1200x675]

Needs Pillow: RETUBED's Python has it (C:\\RETUBED\\app\\python\\python.exe), and so has any Python with Pillow.

The spec (one shot's "annotate" in tools\\docs\\shots.json):

    {
      "units": "px",                       px (the default), pt (points: times the sidecar's pixelsPerPoint), or frac
      "crop": [x, y, w, h] or "<target>",  what to keep, before anything is drawn. Optional
      "crop_pad": 12,                      grows the crop on every side, in the same units. Optional
      "max_width": 1200,                   the widest the result may be. Never scaled up
      "dim": [x, y, w, h] or "<target>",   darkens everything outside this box. Optional
      "dim_amount": 0.55,                  how dark, 0 to 0.9
      "marks": [
        {"box": [x, y, w, h], "n": 1, "badge": "tl"},      a box, with its number at a corner or side
        {"at": [x, y], "n": 2},                             a number alone
        {"arrow": [[x1, y1], [x2, y2]], "n": 3},            an arrow from the first point to the second, its number at
                                                            the tail
        {"box": "<target>", "n": 4}                         a box around a target the capture's sidecar named
      ]                                                     any mark may say "covers": "<what its border lies on, and
    }                                                       why that is right>": covers() passes it over

Coordinates are of the picture as captured, before the crop. A sidecar is the JSON the Unity capture writes beside each
picture: {"pixelsPerPoint": 1.5, "targets": {"build-button": [x, y, w, h]}}, with targets in points of the picture.
A Unity picture's callouts are given in points (or fractions), never pixels: the editor is shot at 150 percent, and a
spec in points lands in the same place at any scale. Points need the sidecar: without it the spec is refused.

A box's border lies all outside the box, so it never covers what the box frames: the accent line against the box, its
dark halo outside it, on whole pixels, and nothing of either inside. Where a border or a badge would reach past an edge
of the (cropped) picture, the picture is widened by just that much in its own color, sampled from that edge, and the
border and the badge sit in the margin; a picture whose marks fit is not widened by a pixel, and one without marks is
its capture, cropped and scaled. The margins count in max_width.

covers() measures, on the picture before the marks are drawn, the strip each border covers (in pieces along each side)
and the disc under each badge, and names the marks that lie on text or detail: edges spread over several rows and
columns, not one straight panel edge or a calm area. shots.py annotate prints them, and check_weenies.py warns of them
(an error with --release). A mark that lies on something on purpose, such as a 3D scene's wire boxes, says what and
why in its "covers".

Every callout has one look: one accent color with a dark halo, so it reads on the game's dark rooms and on light
panels alike, white numbers in a filled badge, and sizes fixed in pixels of the result, whatever the picture's size.
"""
import argparse
import json
import math
import os
import sys

from PIL import Image, ImageDraw, ImageFont, PngImagePlugin

ACCENT = (255, 32, 150)          # one color for every callout
HALO = (12, 12, 16, 190)         # the dark edge that keeps it readable on light backgrounds
WHITE = (255, 255, 255, 255)
STROKE = 4                       # px of the result
HALO_EXTRA = 3                   # px of halo on each side of a stroke
BADGE = 34                       # badge diameter, px of the result
RING = 3                         # the badge's white ring
ARROW_HEAD = 18
RADIUS = 6                       # box corner radius
SUPER = 3                        # drawn this many times larger, then scaled down, for smooth edges
CORNER_OUT = 0.8                 # a corner badge's center, out from the corner on each axis, in badge radii and halo
MAX_WIDTH = 1200
BADGE_PLACES = ("tl", "tr", "bl", "br", "left", "right", "top", "bottom")
TEXT_KEY = "tubekit-docshot"     # PNG text chunk: "annotated <id>" or "placeholder <id>"

FONTS = [r"C:\Windows\Fonts\segoeuib.ttf", r"C:\Windows\Fonts\arialbd.ttf",
         "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"]


class SpecError(ValueError):
    pass


def font(size):
    for f in FONTS:
        if os.path.isfile(f):
            return ImageFont.truetype(f, size)
    try:
        return ImageFont.load_default(size=size)
    except TypeError:
        return ImageFont.load_default()


# ---- the spec ----------------------------------------------------------------------------------------------------

def _is_rect(v):
    return isinstance(v, (list, tuple)) and len(v) == 4 and all(isinstance(n, (int, float)) for n in v)


def _is_point(v):
    return isinstance(v, (list, tuple)) and len(v) == 2 and all(isinstance(n, (int, float)) for n in v)


def problems(spec, size=None, targets=None):
    """[problem sentence] of a spec. size is the picture's (w, h) in px when known, targets the sidecar's names"""
    out = []
    if not isinstance(spec, dict):
        return ["the spec is not an object"]
    known = {"units", "crop", "crop_pad", "max_width", "dim", "dim_amount", "marks", "format"}
    for k in spec:
        if k not in known:
            out.append(f"unknown key '{k}'")
    units = spec.get("units", "px")
    if units not in ("px", "pt", "frac"):
        out.append(f"units must be px, pt, or frac, not '{units}'")

    def rect_ok(v, what):
        if isinstance(v, str):
            if targets is not None and v not in targets:
                out.append(f"{what}: no target named '{v}' in the sidecar")
            return
        if not _is_rect(v):
            out.append(f"{what}: [x, y, w, h] or a target's name")
        elif v[2] <= 0 or v[3] <= 0:
            out.append(f"{what}: width and height must be above 0")

    for key in ("crop", "dim"):
        if key in spec:
            rect_ok(spec[key], key)
    amount = spec.get("dim_amount", 0.55)
    if not isinstance(amount, (int, float)) or not 0 <= amount <= 0.9:
        out.append("dim_amount must be 0 to 0.9")
    mw = spec.get("max_width", MAX_WIDTH)
    if not isinstance(mw, int) or mw < 200:
        out.append("max_width must be a whole number of 200 or more")
    numbers = []
    for i, m in enumerate(spec.get("marks", [])):
        where = f"mark {i + 1}"
        if not isinstance(m, dict):
            out.append(f"{where}: not an object")
            continue
        kinds = [k for k in ("box", "at", "arrow") if k in m]
        if len(kinds) != 1:
            out.append(f"{where}: needs exactly one of box, at, and arrow")
            continue
        kind = kinds[0]
        if kind == "box":
            rect_ok(m["box"], where)
        elif kind == "at" and not _is_point(m["at"]):
            out.append(f"{where}: at must be [x, y]")
        elif kind == "arrow" and not (isinstance(m["arrow"], (list, tuple)) and len(m["arrow"]) == 2
                                      and all(_is_point(p) for p in m["arrow"])):
            out.append(f"{where}: arrow must be [[x1, y1], [x2, y2]]")
        n = m.get("n")
        if n is not None:
            if not isinstance(n, int) or not 1 <= n <= 99:
                out.append(f"{where}: n must be 1 to 99")
            else:
                numbers.append(n)
        elif kind == "at":
            out.append(f"{where}: a number alone needs n")
        if "covers" in m and not (isinstance(m["covers"], str) and m["covers"].strip()):
            out.append(f"{where}: covers says what the border lies on and why that is right, as text")
        if "badge" in m and m["badge"] not in BADGE_PLACES:
            out.append(f"{where}: badge must be one of {', '.join(BADGE_PLACES)}")
    if len(numbers) != len(set(numbers)):
        out.append("a number is used twice")
    if numbers and sorted(numbers) != list(range(1, len(numbers) + 1)):
        out.append("the numbers must run 1, 2, 3 with no gap, as the steps refer to them")
    if size and not out:
        w, h = size
        scale = _scale(spec, None)
        for key in ("crop", "dim"):
            v = spec.get(key)
            if _is_rect(v):
                x, y, rw, rh = [n * s for n, s in zip(v, _axes(units, w, h, scale))]
                if x < -1 or y < -1 or x + rw > w + 1 or y + rh > h + 1:
                    out.append(f"{key} reaches outside the {w} x {h} picture")
    return out


def _scale(spec, sidecar):
    return float((sidecar or {}).get("pixelsPerPoint", 1.0))


def _axes(units, w, h, ppp):
    if units == "frac":
        return (w, h, w, h)
    if units == "pt":
        return (ppp,) * 4
    return (1, 1, 1, 1)


def resolve(spec, size, sidecar=None):
    """the spec with every coordinate in px of the captured picture and every target replaced by its rect"""
    w, h = size
    units = spec.get("units", "px")
    if units == "pt" and not (sidecar and isinstance(sidecar.get("pixelsPerPoint"), (int, float))):
        # points without the capture's scale would be taken as pixels: wrong at any scale but 100 percent
        raise SpecError("units pt needs the capture's sidecar (<id>.json with pixelsPerPoint): take the shot again")
    ppp = _scale(spec, sidecar)
    targets = (sidecar or {}).get("targets", {})
    ax = _axes(units, w, h, ppp)

    def rect(v):
        if isinstance(v, str):
            if v not in targets:
                raise SpecError(f"no target named '{v}' in the sidecar")
            return [n * ppp for n in targets[v]]          # targets are always in points
        return [n * a for n, a in zip(v, ax)]

    def point(p):
        return [p[0] * ax[0], p[1] * ax[1]]

    out = {"max_width": spec.get("max_width", MAX_WIDTH), "dim_amount": spec.get("dim_amount", 0.55), "marks": []}
    pad = spec.get("crop_pad", 0) * ax[0]
    if "crop" in spec:
        x, y, cw, ch = rect(spec["crop"])
        x0, y0 = max(0, x - pad), max(0, y - pad)
        x1, y1 = min(w, x + cw + pad), min(h, y + ch + pad)
        out["crop"] = [x0, y0, x1 - x0, y1 - y0]
    else:
        out["crop"] = [0, 0, w, h]
    if "dim" in spec:
        out["dim"] = rect(spec["dim"])
    for m in spec.get("marks", []):
        r = dict(m)
        if "box" in m:
            r["box"] = rect(m["box"])
        elif "at" in m:
            r["at"] = point(m["at"])
        else:
            r["arrow"] = [point(p) for p in m["arrow"]]
        out["marks"].append(r)
    return out


def layout(resolved):
    """(output size, the transform from captured px to result px)"""
    cx, cy, cw, ch = resolved["crop"]
    s = min(1.0, resolved["max_width"] / cw)
    size = (max(1, round(cw * s)), max(1, round(ch * s)))
    return size, (lambda x, y: ((x - cx) * s, (y - cy) * s)), s


# ---- drawing -----------------------------------------------------------------------------------------------------

def _badge_center(box, place, r):
    """where a badge's center goes beside a box (x0, y0, x1, y1). Its circle never reaches into the box: a corner badge
    sits out on the corner's diagonal, a side badge beside the side, clear of the border"""
    x0, y0, x1, y1 = box
    mx, my = (x0 + x1) / 2, (y0 + y1) / 2
    e = STROKE + HALO_EXTRA                       # the border's width outside the box
    d = (r + HALO_EXTRA) * CORNER_OUT              # a corner badge's offset on each axis
    return {"tl": (x0 - d, y0 - d), "tr": (x1 + d, y0 - d), "bl": (x0 - d, y1 + d), "br": (x1 + d, y1 + d),
            "left": (x0 - e - r, my), "right": (x1 + e + r, my), "top": (mx, y0 - e - r),
            "bottom": (mx, y1 + e + r)}[place]


def _draw_badge(d, c, n, k):
    r = BADGE / 2 * k
    x, y = c
    d.ellipse([x - r - HALO_EXTRA * k, y - r - HALO_EXTRA * k, x + r + HALO_EXTRA * k, y + r + HALO_EXTRA * k],
              fill=HALO)
    d.ellipse([x - r, y - r, x + r, y + r], fill=WHITE)
    d.ellipse([x - r + RING * k, y - r + RING * k, x + r - RING * k, y + r - RING * k], fill=ACCENT + (255,))
    f = font(int((19 if n < 10 else 16) * k))
    d.text((x, y), str(n), font=f, fill=WHITE, anchor="mm")


def _draw_box(d, b, k):
    """the border all outside the box b (x0, y0, x1, y1), so it never covers what the box frames: the accent line
    against the box, its dark halo outside it. Pillow draws an outline's width inward from the rectangle it is given"""
    x0, y0, x1, y1 = b
    s, h = STROKE * k, HALO_EXTRA * k
    d.rounded_rectangle([x0 - s - h, y0 - s - h, x1 + s + h, y1 + s + h], radius=(RADIUS + STROKE + HALO_EXTRA) * k,
                        outline=HALO, width=int(s + h))
    d.rounded_rectangle([x0 - s, y0 - s, x1 + s, y1 + s], radius=(RADIUS + STROKE) * k, outline=ACCENT + (255,),
                        width=int(s))


def _arrow_shape(p1, p2, k):
    (x1, y1), (x2, y2) = p1, p2
    a = math.atan2(y2 - y1, x2 - x1)
    L = ARROW_HEAD * k
    left = (x2 - L * math.cos(a - 0.45), y2 - L * math.sin(a - 0.45))
    right = (x2 - L * math.cos(a + 0.45), y2 - L * math.sin(a + 0.45))
    base = (x2 - L * 0.8 * math.cos(a), y2 - L * 0.8 * math.sin(a))
    return base, [p2, left, right]


def _draw_arrow(d, p1, p2, k):
    base, head = _arrow_shape(p1, p2, k)
    d.line([p1, base], fill=HALO, width=int((STROKE + 2 * HALO_EXTRA) * k))
    d.polygon(head, fill=HALO, outline=HALO, width=int(2 * HALO_EXTRA * k))
    d.line([p1, base], fill=ACCENT + (255,), width=int(STROKE * k))
    d.polygon(head, fill=ACCENT + (255,))


def geometry(res, to):
    """the marks in px of the result before any margin: [{"box": (x0, y0, x1, y1) or None, "arrow": (p1, p2) or None,
    "badge": (center, n) or None}]"""
    out = []
    for m in res["marks"]:
        g = {"box": None, "arrow": None, "badge": None, "covers": m.get("covers")}
        if "box" in m:
            x, y, w, h = m["box"]
            (ax, ay), (bx, by) = to(x, y), to(x + w, y + h)
            g["box"] = (ax, ay, bx, by)
            g["place"] = m.get("badge", "tl")
            if m.get("n"):
                g["badge"] = (_badge_center(g["box"], g["place"], BADGE / 2), m["n"])
        elif "arrow" in m:
            g["arrow"] = (to(*m["arrow"][0]), to(*m["arrow"][1]))
            if m.get("n"):
                g["badge"] = (g["arrow"][0], m["n"])
        else:
            g["badge"] = (to(*m["at"]), m["n"])
        out.append(g)
    return out


def margins(geo, size):
    """(left, top, right, bottom) px the picture is widened by, so every border and badge is whole inside it: 0 on
    every side for a picture whose marks fit"""
    w, h = size
    e = STROKE + HALO_EXTRA
    rb = BADGE / 2 + HALO_EXTRA
    xs0, ys0, xs1, ys1 = [0.0], [0.0], [float(w)], [float(h)]
    for g in geo:
        if g["box"]:
            x0, y0, x1, y1 = g["box"]
            xs0.append(x0 - e); ys0.append(y0 - e); xs1.append(x1 + e); ys1.append(y1 + e)
        if g["badge"]:
            (cx, cy), _ = g["badge"]
            xs0.append(cx - rb); ys0.append(cy - rb); xs1.append(cx + rb); ys1.append(cy + rb)
    return (math.ceil(-min(xs0)), math.ceil(-min(ys0)), math.ceil(max(xs1) - w), math.ceil(max(ys1) - h))


def edge_color(img, sides):
    """the picture's own background at the edges it is widened on: the median of their outermost pixels"""
    w, h = img.size
    px = []
    left, top, right, bottom = sides
    if left:
        px += [img.getpixel((0, y)) for y in range(h)]
    if right:
        px += [img.getpixel((w - 1, y)) for y in range(h)]
    if top:
        px += [img.getpixel((x, 0)) for x in range(w)]
    if bottom:
        px += [img.getpixel((x, h - 1)) for x in range(w)]
    if not px:
        return (0, 0, 0)
    return tuple(sorted(p[i] for p in px)[len(px) // 2] for i in range(3))


def _base(picture, res, size, to):
    cx, cy, cw, ch = res["crop"]
    base = picture.crop((round(cx), round(cy), round(cx + cw), round(cy + ch)))
    if base.size != size:
        base = base.resize(size, Image.LANCZOS)
    if "dim" in res:
        x, y, w, h = res["dim"]
        (ax, ay), (bx, by) = to(x, y), to(x + w, y + h)
        dark = Image.blend(base, Image.new("RGB", size, (0, 0, 0)), res["dim_amount"])
        mask = Image.new("L", size, 255)
        ImageDraw.Draw(mask).rounded_rectangle([ax, ay, bx, by], radius=RADIUS, fill=0)
        base = Image.composite(dark, base, mask)
    return base


def prepare(picture, spec, sidecar=None):
    """(the picture cropped, scaled, dimmed, and widened by its margins, the marks' geometry in its px)"""
    picture = picture.convert("RGB")
    bad = problems(spec, None, (sidecar or {}).get("targets") if sidecar else None)
    if bad:
        raise SpecError("; ".join(bad))
    res = resolve(spec, picture.size, sidecar)
    size, to, s = layout(res)
    geo = geometry(res, to)
    left, top, right, bottom = margins(geo, size)
    widest = res["max_width"]
    for _ in range(3):                    # the margins count in the widest the result may be: scale down to keep it
        if size[0] + left + right <= widest:
            break
        res["max_width"] = max(50, widest - left - right - 1)
        size, to, s = layout(res)
        geo = geometry(res, to)
        left, top, right, bottom = margins(geo, size)
    base = _base(picture, res, size, to)
    if left or top or right or bottom:
        wide = Image.new("RGB", (size[0] + left + right, size[1] + top + bottom), edge_color(base, (left, top, right, bottom)))
        wide.paste(base, (left, top))
        base = wide

        def move(p):
            return (p[0] + left, p[1] + top)
        for g in geo:
            if g["box"]:
                x0, y0, x1, y1 = g["box"]
                g["box"] = (x0 + left, y0 + top, x1 + left, y1 + top)
            if g["arrow"]:
                g["arrow"] = (move(g["arrow"][0]), move(g["arrow"][1]))
            if g["badge"]:
                g["badge"] = (move(g["badge"][0]), g["badge"][1])
    return base, geo


def render(picture, spec, sidecar=None):
    """the annotated picture (RGB) of a PIL picture and a spec"""
    base, geo = prepare(picture, spec, sidecar)
    size = base.size
    k = SUPER
    boxes = Image.new("RGBA", (size[0] * k, size[1] * k), (0, 0, 0, 0))
    over = Image.new("RGBA", (size[0] * k, size[1] * k), (0, 0, 0, 0))
    d = ImageDraw.Draw(over)
    for g in geo:
        if g["box"]:
            # on whole pixels, outward, and drawn on a layer of its own whose inside is then cleared: the rounded
            # corners of the line turn outside the box, and nothing of the border is left on what the box frames
            ax, ay, bx, by = math.floor(g["box"][0]), math.floor(g["box"][1]), math.ceil(g["box"][2]), math.ceil(g["box"][3])
            layer = Image.new("RGBA", boxes.size, (0, 0, 0, 0))
            _draw_box(ImageDraw.Draw(layer), [ax * k, ay * k, bx * k, by * k], k)
            ImageDraw.Draw(layer).rectangle([ax * k, ay * k, bx * k - 1, by * k - 1], fill=(0, 0, 0, 0))
            boxes.alpha_composite(layer)
        elif g["arrow"]:
            p1, p2 = g["arrow"]
            _draw_arrow(d, (p1[0] * k, p1[1] * k), (p2[0] * k, p2[1] * k), k)
    for g in geo:                                         # numbers last, on top of every line
        if g["badge"]:
            (cx, cy), n = g["badge"]
            _draw_badge(d, (cx * k, cy * k), n, k)
    out = base.convert("RGBA")
    if any(g["box"] for g in geo):
        # the borders scaled down by an even average of each pixel's samples: nothing spills past the box's edge
        out.alpha_composite(boxes.resize(size, Image.BOX))
    out.alpha_composite(over.resize(size, Image.LANCZOS))
    return out.convert("RGB")


# ---- what a mark covers ------------------------------------------------------------------------------------------

COVER_EDGE = 30            # a pixel is an edge when a channel differs this much from its right or lower neighbor
COVER_SHARE = 0.06         # a piece of a strip covers detail when more than this share of its pixels are edges,
COVER_SPREAD = 3           # spread over at least this many rows and this many columns: text, not one straight line (a
                           # panel's edge along or across the strip) and not a calm area of another color
COVER_PIECE = 24           # the length of the pieces a border's strip is measured in, px
COVER_BADGE = 0.03         # a badge covers detail at a lower share: its disc is larger than a piece, and a few letters
                           # under it are a whole word lost


def _edges(img, r):
    """[(x, y)] of the edge pixels of img in the rectangle r (x0, y0, x1, y1), and the count of its pixels"""
    w, h = img.size
    x0, y0, x1, y1 = (int(round(v)) for v in r)
    x0, y0, x1, y1 = max(0, x0), max(0, y0), min(w, x1), min(h, y1)
    if x1 <= x0 or y1 <= y0:
        return [], 0
    ex, ey = min(w, x1 + 1), min(h, y1 + 1)
    data = list(img.crop((x0, y0, ex, ey)).getdata())
    cw = ex - x0

    def at(x, y):
        return data[(y - y0) * cw + (x - x0)]

    out = []
    for y in range(y0, y1):
        for x in range(x0, x1):
            p = at(x, y)
            for q in ((at(x + 1, y) if x + 1 < ex else None), (at(x, y + 1) if y + 1 < ey else None)):
                if q is not None and max(abs(p[i] - q[i]) for i in range(3)) > COVER_EDGE:
                    out.append((x, y))
                    break
    return out, (x1 - x0) * (y1 - y0)


def _covered(edges, n, least=None):
    if not n:
        return 0.0
    share = len(edges) / n
    rows, cols = len({y for _, y in edges}), len({x for x, _ in edges})
    least = COVER_SHARE if least is None else least
    return share if share > least and rows >= COVER_SPREAD and cols >= COVER_SPREAD else 0.0


def _side_share(img, r, along_x):
    """the most a piece of one side's strip r covers"""
    x0, y0, x1, y1 = r
    worst, a, end = 0.0, (x0 if along_x else y0), (x1 if along_x else y1)
    while a < end:
        b = min(end, a + COVER_PIECE)
        piece = (a, y0, b, y1) if along_x else (x0, a, x1, b)
        worst = max(worst, _covered(*_edges(img, piece)))
        a = b
    return worst


def covers(picture, spec, sidecar=None, old=False):
    """[(badge number or "mark N", "border" or "badge", share)] of every mark whose border or badge lies on text or
    detail of the picture: the strip it covers, measured on the picture before the marks are drawn, in pieces, so a
    word under one side is not lost in a long box. old: the border as it was drawn before 2026-12-22 (inward from the
    box's edge, badges on the corner and kept inside the picture), to show what this finds"""
    if old:
        picture = picture.convert("RGB")
        res = resolve(spec, picture.size, sidecar)
        size, to, s = layout(res)
        base = _base(picture, res, size, to)
        geo = geometry(res, to)
    else:
        base, geo = prepare(picture, spec, sidecar)
    out = []
    e, rb = STROKE + HALO_EXTRA, BADGE / 2 + HALO_EXTRA
    for i, g in enumerate(geo):
        name = g["badge"][1] if g["badge"] else f"mark {i + 1}"
        if g["covers"] and not old:          # the shot says what it lies on, and why that is right
            continue
        if g["box"]:
            x0, y0, x1, y1 = g["box"]
            if old:                                   # from HALO_EXTRA outside to STROKE + HALO_EXTRA inside
                a, b = HALO_EXTRA, STROKE + HALO_EXTRA
            else:                                     # all outside, with the pixel its smooth outer edge reaches
                a, b = e + 1, 0
            # the four sides, not the corners: there the border turns round inside the corner's square
            sides = [((x0, y0 - a, x1, y0 + b), True), ((x0, y1 - b, x1, y1 + a), True),
                     ((x0 - a, y0, x0 + b, y1), False), ((x1 - b, y0, x1 + a, y1), False)]
            share = max(_side_share(base, r, along) for r, along in sides)
            if share:
                out.append((name, "border", share))
        if g["badge"]:
            c = g["badge"][0]
            if old:
                if g["box"]:
                    x0, y0, x1, y1 = g["box"]
                    r, mx, my = BADGE / 2, (x0 + x1) / 2, (y0 + y1) / 2
                    c = {"tl": (x0, y0), "tr": (x1, y0), "bl": (x0, y1), "br": (x1, y1), "left": (x0 - r - 4, my),
                         "right": (x1 + r + 4, my), "top": (mx, y0 - r - 4), "bottom": (mx, y1 + r + 4)}[g["place"]]
                c = (min(max(c[0], rb + 2), base.size[0] - rb - 2), min(max(c[1], rb + 2), base.size[1] - rb - 2))
            edges, _ = _edges(base, (c[0] - rb, c[1] - rb, c[0] + rb, c[1] + rb))
            disc = [(x, y) for x, y in edges if (x - c[0]) ** 2 + (y - c[1]) ** 2 <= rb * rb]
            share = _covered(disc, int(math.pi * rb * rb), COVER_BADGE)
            if share:
                out.append((name, "badge", share))
    return out


# ---- files -------------------------------------------------------------------------------------------------------

def save(img, path, note):
    """writes PNG (with the note in a text chunk) or JPEG by the file's extension"""
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    if path.lower().endswith((".jpg", ".jpeg")):
        img.convert("RGB").save(path, "JPEG", quality=85, optimize=True, progressive=True,
                                comment=note.encode("utf-8"))
    else:
        info = PngImagePlugin.PngInfo()
        info.add_text(TEXT_KEY, note)
        img.save(path, "PNG", optimize=True, pnginfo=info)


def note_of(path):
    """the note save() wrote into a picture, or None"""
    try:
        with Image.open(path) as im:
            if TEXT_KEY in getattr(im, "text", {}):
                return im.text[TEXT_KEY]
            c = im.info.get("comment")
            return c.decode("utf-8", "replace") if isinstance(c, bytes) else c
    except OSError:
        return None


def is_placeholder(path):
    n = note_of(path)
    return bool(n and n.startswith("placeholder"))


def placeholder(shot_id, size=(1200, 675), text=None):
    """a gray card with the shot's ID, for a page written before its picture is taken"""
    w, h = size
    img = Image.new("RGB", size, (92, 92, 98))
    d = ImageDraw.Draw(img)
    for x in range(-h, w, 40):
        d.line([(x, h), (x + h, 0)], fill=(100, 100, 106), width=14)
    d.rectangle([0, 0, w - 1, h - 1], outline=ACCENT, width=6)
    d.text((w / 2, h / 2 - 22), "Picture not taken yet", font=font(34), fill=(235, 235, 235), anchor="mm")
    d.text((w / 2, h / 2 + 26), text or shot_id, font=font(24), fill=(235, 235, 235), anchor="mm")
    return img


def annotate_file(src, spec, dest, sidecar=None, shot_id=None):
    with Image.open(src) as im:
        out = render(im, spec, sidecar)
    save(out, dest, "annotated " + (shot_id or os.path.splitext(os.path.basename(dest))[0]))
    return out.size


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("picture", nargs="?")
    ap.add_argument("spec", nargs="?")
    ap.add_argument("out", nargs="?")
    ap.add_argument("--sidecar")
    ap.add_argument("--placeholder", metavar="SHOT_ID")
    ap.add_argument("--size", default="1200x675")
    a = ap.parse_args(argv)
    if a.placeholder:
        dest = a.picture
        if not dest:
            ap.error("--placeholder needs the output file")
        w, h = (int(n) for n in a.size.lower().split("x"))
        save(placeholder(a.placeholder, (w, h)), dest, "placeholder " + a.placeholder)
        print(dest)
        return 0
    if not (a.picture and a.spec and a.out):
        ap.error("give the picture, the spec, and the output file")
    with open(a.spec, encoding="utf-8") as f:
        spec = json.load(f)
    sidecar = None
    if a.sidecar:
        with open(a.sidecar, encoding="utf-8") as f:
            sidecar = json.load(f)
    try:
        size = annotate_file(a.picture, spec, a.out, sidecar)
    except SpecError as e:
        print(f"{a.spec}: {e}", file=sys.stderr)
        return 1
    print(f"{a.out}: {size[0]} x {size[1]}, {os.path.getsize(a.out) // 1024} KB")
    return 0


if __name__ == "__main__":
    sys.exit(main())
