"""Writes the in-game skin test mod's item packages: tests\\skins\\mod\\items\\ (four skins on the game's items),
tests\\skins\\mod\\items\\mistakes\\ (a skin of each kind of mistake, and one that is right), and
tests\\skins\\mod\\items\\parts\\ (props with game parts, PARTS_ITEMS). The textures are drawn here, in code. Nothing
comes from a game or a mod.

    python make_package.py          writes both packages (deterministic: the same files every time)

The textures are TubeKit's .f45t, 512 x 512, every mip, color maps:

  grid.f45t    the glove tests' grid (tests\\gloves\\make_package.py): four quarters of four colors, a checker in each,
               white lines, and the quarter's number. DXT1. The replace skin's base map
  paint.f45t   an overlay with clear and painted parts. DXT5, its alpha in 4 x 4 blocks of one value:
                 left half (x below 224)      clear, alpha 0: the game's texture shows
                 x 224 to 255                 a band of PAINT_HALF at alpha 128
                 right half, top half         solid PAINT_TOP, alpha 255
                 right half, bottom half      solid PAINT_BOTTOM, alpha 255
               x and y as the picture is seen, y down from the top. The overlay suite samples each part (PAINT_REGIONS
               gives them in UV terms, v up)

The skins (SKINS names them for the suites):
  GridReplace   Test Grid on G17Gen3: its material G17Gen3 replaced by the grid, and FootlongStandard_Metal_Black (the
                striker, a material with no base map) tinted TINT
  PaintOverlay  Test Paint on G17Gen3: the paint laid over the material G17Gen3
  ReceiverPaint Test Receiver on M24A1 and M24A2, a skin of two items: the paint over M24Receiver
  FrameTint     Test Frame Tint on Modern1911: the material Modern1911 tinted, no map
"""
import importlib.util
import json
import os
import shutil
import struct

HERE = os.path.dirname(os.path.abspath(__file__))
PACKAGE = os.path.join(HERE, "mod", "items")
MISTAKES = os.path.join(PACKAGE, "mistakes")


def _gloves():
    """the glove tests' make_package.py, by its path: both files have one name"""
    spec = importlib.util.spec_from_file_location("tubekit_gloves_make_package", os.path.join(HERE, "..", "gloves", "make_package.py"))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


gloves = _gloves()  # the grid of the glove tests, and its DXT1 writer

SIZE = 512
PAINT_HALF = (255, 140, 0)
PAINT_TOP = (230, 30, 200)
PAINT_BOTTOM = (30, 210, 220)
TINT = [1.0, 0.1, 0.8]
FRAME_TINT = [0.3, 0.9, 0.3]
# u0, v0, u1, v1 of each part of the paint in UV terms (v up), and what the overlay suite expects there
PAINT_REGIONS = {"clear": (0.0, 0.0, 224 / 512, 1.0), "top": (0.5, 0.5, 1.0, 1.0), "bottom": (0.5, 0.0, 1.0, 0.5)}
SKINS = {"GridReplace": "Test Grid", "PaintOverlay": "Test Paint", "ReceiverPaint": "Test Receiver", "FrameTint": "Test Frame Tint"}


def paint_pixels():
    """rows of (r, g, b, a), row 0 at the top of the picture"""
    rows = []
    for y in range(SIZE):
        row = []
        for x in range(SIZE):
            if x < 224:
                row.append((0, 0, 0, 0))
            elif x < 256:
                row.append(PAINT_HALF + (128,))
            elif y < SIZE // 2:
                row.append(PAINT_TOP + (255,))
            else:
                row.append(PAINT_BOTTOM + (255,))
        rows.append(row)
    return rows


def half_rgba(rows):
    h, w = len(rows), len(rows[0])
    out = []
    for y in range(0, h, 2):
        row = []
        for x in range(0, w, 2):
            ps = [rows[yy][xx] for yy in (y, min(y + 1, h - 1)) for xx in (x, min(x + 1, w - 1))]
            row.append(tuple(sum(p[k] for p in ps) // 4 for k in range(4)))
        out.append(row)
    return out


def dxt5(rows, w, h):
    """each 4 x 4 block as one color and one alpha, its pixels' means: an alpha block (a0 = a1, every index 0) and a
    DXT1 color block"""
    out = bytearray()
    for by in range(0, h, 4):
        for bx in range(0, w, 4):
            n = 0
            acc = [0, 0, 0, 0]
            for y in range(by, min(by + 4, h)):
                for x in range(bx, min(bx + 4, w)):
                    for k in range(4):
                        acc[k] += rows[y][x][k]
                    n += 1
            a = acc[3] // n
            c = gloves.rgb565(tuple(v // n for v in acc[:3]))
            out += bytes([a, a]) + b"\0" * 6 + struct.pack("<HHI", c, c, 0)
    return bytes(out)


def f45t_dxt5(rows):
    """every mip, largest first, rows bottom first as Unity stores them"""
    data, mips = b"", 0
    cur = list(reversed(rows))
    while True:
        h, w = len(cur), len(cur[0])
        data += dxt5(cur, w, h)
        mips += 1
        if w == 1 and h == 1:
            break
        cur = half_rgba(cur)
    return b"F45T" + struct.pack("<HHIIIII", 1, 0, SIZE, SIZE, 12, mips, len(data)) + data


ITEMS = {
    "format": "tubekit.items",
    "version": 8,
    "minReader": 1,
    "producer": "make_package.py",
    "source": "made up for TubeKit's in-game skin tests",
    "items": [],
    "skins": [
        {"id": "GridReplace", "name": SKINS["GridReplace"], "items": ["G17Gen3"],
         "materials": [{"material": "G17Gen3", "mode": "replace", "base": "tex/grid.f45t"},
                       {"material": "FootlongStandard_Metal_Black", "color": TINT}]},
        {"id": "PaintOverlay", "name": SKINS["PaintOverlay"], "items": ["G17Gen3"],
         "materials": [{"material": "G17Gen3", "base": "tex/paint.f45t"}]},
        {"id": "ReceiverPaint", "name": SKINS["ReceiverPaint"], "items": ["M24A1", "extref://footlong.base/M24A2"],
         "materials": [{"material": "M24Receiver", "base": "tex/paint.f45t"}]},
        {"id": "FrameTint", "name": SKINS["FrameTint"], "items": ["Modern1911"],
         "materials": [{"material": "Modern1911", "color": FRAME_TINT}]},
    ],
}

# each kind of mistake. Read: MissingFile is skipped with its reason. When the content is up: NoSuchItem is left out on
# its item. At the item's first copy: NoSuchMaterial and OtherShader are left out, and TintOnlyNoBase when it is chosen.
# StillLoads is right, and Modern1911 draws with it
MISTAKES_ITEMS = {
    "format": "tubekit.items",
    "version": 8,
    "minReader": 1,
    "producer": "make_package.py",
    "source": "made up for TubeKit's in-game skin tests: each kind of mistake",
    "items": [],
    "skins": [
        {"id": "MissingFile", "name": "Missing File", "items": ["Modern1911"],
         "materials": [{"material": "Modern1911", "base": "tex/none.f45t"}]},
        {"id": "NoSuchItem", "name": "No Such Item", "items": ["NotAGameItem_TubeKitTest"],
         "materials": [{"material": "Anything", "color": [1, 0, 0]}]},
        {"id": "NoSuchMaterial", "name": "No Such Material", "items": ["Modern1911"],
         "materials": [{"material": "NotAMaterial_TubeKitTest", "color": [1, 0, 0]}]},
        {"id": "OtherShader", "name": "Other Shader", "items": ["Reflex_MicroT2"],
         "materials": [{"material": "A_T2_Sight_Lens", "color": [1, 0, 0]}]},
        {"id": "StillLoads", "name": "Still Loads", "items": ["Modern1911"],
         "materials": [{"material": "Modern1911", "color": FRAME_TINT}]},
        {"id": "TintOnlyNoBase", "name": "Tint Only No Base", "items": ["Modern1911"],
         "materials": [{"material": "Modern1911_EmissiveSights", "base": "tex/paint.f45t"}]},
    ],
}


def part_prop(iid, name, nodes):
    """a gray box to pick up, with game parts on it, listed in the VendO's TubeKit Tests folder"""
    return {"id": iid, "kind": "prop", "name": name, "mass": 0.8,
            "nodes": [{"name": "Box", "primitive": "cube", "materials": ["Gray"], "scale": [0.12, 0.04, 0.24],
                       "colliders": [{"shape": "box", "size": [0.12, 0.04, 0.24]}]}] + nodes,
            "grab": {"points": [{"name": "Grip", "node": "Box", "copyFrom": "LootItem_JuiceGlass"}]},
            "vendo": {"name": name, "type": "misc", "folders": ["path:Tools and Toys/TubeKit Tests"],
                      "description": "A made-up box for TubeKit's game part tests."}}


# game parts on props: one part of the pistol and one whole game item with its colliders, the same item without them,
# and each mistake the game finds (an item it does not have, a path the item does not have), each beside a part that is
# right, so the item is built without the one left out
PARTS = os.path.join(PACKAGE, "parts")
SLIDE, WHOLE = {"item": "G17Gen3", "part": "G17Gen3_Slide"}, {"item": "Modern1911", "colliders": True}
PARTS_ITEMS = {
    "format": "tubekit.items",
    "version": 8,
    "minReader": 8,
    "producer": "make_package.py",
    "source": "made up for TubeKit's in-game game part tests",
    "materials": [{"id": "Gray", "color": [0.55, 0.55, 0.57], "roughness": 0.7}],
    "items": [
        part_prop("PartBox", "Part Box", [{"name": "Slide", "parent": "Box", "pos": [0, 0.04, 0.02], "gamePart": SLIDE},
                                          {"name": "Whole", "pos": [0, 0.08, -0.03], "rot": [0, 0.70711, 0, 0.70711], "gamePart": WHOLE}]),
        part_prop("PartNoColliders", "Part No Colliders", [{"name": "Whole", "pos": [0, 0.08, 0], "gamePart": {"item": "Modern1911"}}]),
        part_prop("PartMistakes", "Part Mistakes", [{"name": "Slide", "pos": [0, 0.04, 0], "gamePart": SLIDE},
                                                    {"name": "NoItem", "gamePart": {"item": "NotAGameItem_TubeKitTest"}},
                                                    {"name": "NoPath", "gamePart": {"item": "G17Gen3", "part": "NotAnObject_TubeKitTest"}}]),
    ],
}


def write(name, data, root):
    p = os.path.join(root, *name.split("/"))
    os.makedirs(os.path.dirname(p), exist_ok=True)
    with open(p, "wb") as f:
        f.write(data if isinstance(data, bytes) else data.encode("utf-8"))


def main():
    if os.path.isdir(PACKAGE):
        shutil.rmtree(PACKAGE)
    paint = f45t_dxt5(paint_pixels())
    write("tex/grid.f45t", gloves.f45t(gloves.grid_pixels()), PACKAGE)
    write("tex/paint.f45t", paint, PACKAGE)
    write("items.json", json.dumps(ITEMS, indent=2) + "\n", PACKAGE)
    write("tex/paint.f45t", paint, MISTAKES)
    write("items.json", json.dumps(MISTAKES_ITEMS, indent=2) + "\n", MISTAKES)
    write("items.json", json.dumps(PARTS_ITEMS, indent=2) + "\n", PARTS)
    print("wrote the skin test packages (4 skins, 2 textures, 6 skins of mistakes, and 3 props with game parts)")


if __name__ == "__main__":
    main()
