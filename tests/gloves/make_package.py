"""Writes the in-game glove test mod's item package (tests\\gloves\\mod\\items\\): three glove skins with textures drawn
here, in code, and the docs' sample gloves (tests\\docs\\shotmod\\items\\gloves\\: Rail Kit's Gloves of the page
A glove skin, on the same grid). Nothing comes from a game or a mod.

    python make_package.py          writes both packages (deterministic: the same files every time)

The textures are TubeKit's .f45t (DXT1, every mip, color), 512 x 512, drawn so a picture tells where each part of the
UV layout lands and whether a hand is mirrored:

  grid.f45t     four quarters of four colors (top left red, top right green, bottom left blue, bottom right yellow),
                each a checker of a light and a dark shade in 32-pixel cells, white lines every 64 pixels, and the
                quarter's number 1 to 4 in black, upright as written (it reads mirrored on a mirrored hand)
  stripes.f45t  wide stripes of magenta and cyan across, with a black band every 128 pixels, for the second glove

PATTERN_COLORS names each quarter's color: the in-game suite counts pixels near them in its pictures.
"""
import json
import os
import shutil
import struct

HERE = os.path.dirname(os.path.abspath(__file__))
PACKAGE = os.path.join(HERE, "mod", "items")
DOCS_PACKAGE = os.path.join(HERE, "..", "docs", "shotmod", "items", "gloves")
SIZE = 512

# the quarters' light shades, top left, top right, bottom left, bottom right (in the texture's own picture, v up)
PATTERN_COLORS = {"red": (230, 40, 40), "green": (40, 200, 60), "blue": (40, 80, 230), "yellow": (240, 220, 40)}
STRIPE_COLORS = {"magenta": (220, 40, 200), "cyan": (40, 210, 220)}

# digits 1 to 4 in a 5 x 7 block font, top row first
DIGITS = {
    1: ["..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###."],
    2: [".###.", "#...#", "....#", "...#.", "..#..", ".#...", "#####"],
    3: ["####.", "....#", "....#", ".###.", "....#", "....#", "####."],
    4: ["...#.", "..##.", ".#.#.", "#..#.", "#####", "...#.", "...#."],
}


def shade(c, f):
    return tuple(max(0, min(255, int(round(x * f)))) for x in c)


def grid_pixels():
    """rows of (r, g, b), row 0 at the top of the picture"""
    order = [("red", 1), ("green", 2), ("blue", 3), ("yellow", 4)]
    half = SIZE // 2
    rows = []
    for y in range(SIZE):
        row = []
        for x in range(SIZE):
            q = (1 if x >= half else 0) + (2 if y >= half else 0)
            base = PATTERN_COLORS[order[q][0]]
            light = ((x // 32) + (y // 32)) % 2 == 0
            c = base if light else shade(base, 0.6)
            if x % 64 < 4 or y % 64 < 4:
                c = (255, 255, 255)
            row.append(c)
        rows.append(row)
    # each quarter's number in black, 8 pixels a block, in the middle of the quarter
    for q, (_, digit) in enumerate(order):
        x0 = (half if q % 2 else 0) + half // 2 - 20
        y0 = (half if q >= 2 else 0) + half // 2 - 28
        for by, line in enumerate(DIGITS[digit]):
            for bx, ch in enumerate(line):
                if ch != "#":
                    continue
                for y in range(y0 + by * 8, y0 + by * 8 + 8):
                    for x in range(x0 + bx * 8, x0 + bx * 8 + 8):
                        rows[y][x] = (0, 0, 0)
    return rows


def stripe_pixels():
    rows = []
    for y in range(SIZE):
        c = STRIPE_COLORS["magenta"] if (y // 64) % 2 == 0 else STRIPE_COLORS["cyan"]
        if y % 128 < 8:
            c = (0, 0, 0)
        rows.append([c] * SIZE)
    return rows


def rgb565(c):
    r, g, b = c
    return ((r * 31 + 127) // 255) << 11 | ((g * 63 + 127) // 255) << 5 | ((b * 31 + 127) // 255)


def dxt1(rows, w, h):
    """each 4 x 4 block as one color, its pixels' mean (exact where the picture is flat in 4 x 4 blocks, as mip 0 is)"""
    out = bytearray()
    for by in range(0, h, 4):
        for bx in range(0, w, 4):
            n = 0
            acc = [0, 0, 0]
            for y in range(by, min(by + 4, h)):
                for x in range(bx, min(bx + 4, w)):
                    for k in range(3):
                        acc[k] += rows[y][x][k]
                    n += 1
            c = rgb565(tuple(a // n for a in acc))
            out += struct.pack("<HHI", c, c, 0)
    return bytes(out)


def half(rows):
    h, w = len(rows), len(rows[0])
    out = []
    for y in range(0, h, 2):
        row = []
        for x in range(0, w, 2):
            ps = [rows[yy][xx] for yy in (y, min(y + 1, h - 1)) for xx in (x, min(x + 1, w - 1))]
            row.append(tuple(sum(p[k] for p in ps) // 4 for k in range(3)))
        out.append(row)
    return out


def f45t(rows):
    """every mip, largest first. Unity stores a texture's rows bottom first: row 0 of the data is the bottom of the picture"""
    data, mips = b"", 0
    cur = list(reversed(rows))
    while True:
        h, w = len(cur), len(cur[0])
        data += dxt1(cur, w, h)
        mips += 1
        if w == 1 and h == 1:
            break
        cur = half(cur)
    return b"F45T" + struct.pack("<HHIIIII", 1, 0, SIZE, SIZE, 10, mips, len(data)) + data


ITEMS = {
    "format": "tubekit.items",
    "version": 7,
    "minReader": 1,
    "producer": "make_package.py",
    "source": "made up for TubeKit's in-game glove tests",
    "items": [
        {"id": "TestGridGloves", "kind": "gloves", "name": "Test Grid Gloves",
         "gloves": {"template": "Gloves_Tactical_1", "material": {"base": "tex/grid.f45t"}},
         "vendo": {"description": "Made-up gloves for TubeKit's tests: a grid of four colors."}},
        {"id": "TestStripeGloves", "kind": "gloves", "name": "Test Stripe Gloves",
         "gloves": {"template": "Gloves_Utility_1", "material": {"base": "tex/stripes.f45t", "color": [1, 1, 1]}},
         "vendo": {"description": "Made-up gloves for TubeKit's tests: stripes of two colors."}},
        {"id": "TestCamoGridGloves", "kind": "gloves", "name": "Test Camo Grid Gloves",
         "gloves": {"template": "Gloves_Camo_1", "material": {"base": "tex/grid.f45t"}},
         "vendo": {"description": "Made-up gloves for TubeKit's tests: the grid on a camouflage glove's mesh."}},
    ],
}


# Rail Kit's gloves, as TubeKit for Unity writes the page's Gloves (docs\\weenies\\item-glove-skin.md)
DOCS_ITEMS = {
    "format": "tubekit.items",
    "version": 7,
    "minReader": 1,
    "producer": "make_package.py",
    "source": "the sample gloves of TubeKit 4 Weenies, drawn in code",
    "items": [
        {"id": "Gloves", "kind": "gloves", "name": "Gloves",
         "gloves": {"template": "Gloves_Tactical_1", "material": {"base": "tex/grid.f45t"}},
         "vendo": {"description": "Work gloves for the Rail Kit."}},
    ],
}


def write(name, data, root=None):
    p = os.path.join(root or PACKAGE, *name.split("/"))
    os.makedirs(os.path.dirname(p), exist_ok=True)
    with open(p, "wb") as f:
        f.write(data if isinstance(data, bytes) else data.encode("utf-8"))


def main():
    grid = f45t(grid_pixels())
    if os.path.isdir(PACKAGE):
        shutil.rmtree(PACKAGE)
    write("tex/grid.f45t", grid)
    write("tex/stripes.f45t", f45t(stripe_pixels()))
    write("items.json", json.dumps(ITEMS, indent=2) + "\n")
    if os.path.isdir(DOCS_PACKAGE):
        shutil.rmtree(DOCS_PACKAGE)
    write("tex/grid.f45t", grid, DOCS_PACKAGE)
    write("items.json", json.dumps(DOCS_ITEMS, indent=2) + "\n", DOCS_PACKAGE)
    print("wrote the glove test package (3 gloves, 2 textures) and the docs' sample gloves")


if __name__ == "__main__":
    main()
