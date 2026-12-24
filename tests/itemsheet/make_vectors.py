"""The item sheet's made-up vectors (docs\\ITEM_SHEET.md): a sample pistol drawn in code, numbers of no game.

    python tests\\itemsheet\\make_vectors.py        writes them into tests\\itemsheet\\vectors

SamplePistol has a frame, a slide, and a sight on the slide that is an item of its own, each with one renderer and a
small mesh of a few triangles in the hand sheet's mesh format (one hand, side 0, one bone that is no joint, the identity
as its bind pose, every weight 1 on that bone), two materials with a base map and one without, and one 2 x 2 picture
per base map. test_itemsheet.py checks that the files in vectors are what this writes.
"""
import json
import os
import struct
import sys
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
VECTORS = os.path.join(HERE, "vectors")

PICTURES = {"SamplePistol.SamplePistol_BC.item.png": [(90, 90, 95, 255), (120, 60, 50, 255), (60, 120, 50, 255), (50, 60, 120, 255)],
            "SamplePistol.SampleSight_BC.item.png": [(20, 20, 20, 255)] * 4}


def png(pixels, w=2, h=2):
    """a small RGBA PNG from pixels, row by row"""
    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)
    raw = b"".join(b"\x00" + bytes(c for px in pixels[y * w:(y + 1) * w] for c in px) for y in range(h))
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)) +
            chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


IDENTITY = [1.0 if r == c else 0.0 for r in range(4) for c in range(4)]


def mesh_bytes(positions, uvs, submeshes, side=0, joints=(-1,), bind=None, version=1, hands=1):
    """an .itemmesh file: the hand sheet's mesh format with one hand (or broken values, as given)"""
    nv = len(positions) // 3
    nb = len(joints)
    out = bytearray(b"TKHM") + struct.pack("<II", version, hands)
    for _ in range(hands):
        out += struct.pack("<5I", side, nv, nb, len(submeshes), 3)
        out += struct.pack(f"<{nb}i", *joints)
        out += struct.pack(f"<{16 * nb}f", *((bind or IDENTITY) * nb))
        out += struct.pack(f"<{len(positions)}f", *positions)
        out += struct.pack(f"<{nv * 3}f", *([0.0, 1.0, 0.0] * nv))
        out += struct.pack(f"<{len(uvs)}f", *uvs)
        out += struct.pack(f"<{nv * 4}H", *([0] * (nv * 4)))
        out += struct.pack(f"<{nv * 4}f", *([1.0, 0.0, 0.0, 0.0] * nv))
        for s in submeshes:
            out += struct.pack(f"<I{len(s)}I", len(s), *s)
        side += 1
    return bytes(out)


QUAD = [-0.01, 0.0, -0.08, 0.01, 0.0, -0.08, -0.01, 0.0, 0.08, 0.01, 0.0, 0.08]
QUAD_UV = [0.0, 0.0, 1.0, 0.0, 0.0, 1.0, 1.0, 1.0]
MESHES = {
    "SamplePistol.0.itemmesh": (QUAD, QUAD_UV, [[0, 2, 1, 1, 2, 3]]),
    "SamplePistol.1.itemmesh": (QUAD, QUAD_UV, [[0, 2, 1], [1, 2, 3]]),
    "SamplePistol.2.itemmesh": ([-0.005, 0.0, 0.0, 0.005, 0.0, 0.0, 0.0, 0.01, 0.0], [0.0, 0.0, 1.0, 0.0, 0.5, 1.0], [[0, 2, 1]]),
}

HEAD = {"tubekit": "1.2.0", "retubed": "0.2.20", "game": "v000000", "unity": "6000.3.3f1", "written": "2026-12-22T00:00:00Z"}


def made_item():
    return dict({"format": "tubekit.item", "version": 1, "id": "SamplePistol", "contentId": "extref://footlong.base/SamplePistol",
                 "name": "Sample Pistol"}, **HEAD, **{
        "objects": [
            {"name": "SamplePistol", "path": "", "parent": None},
            {"name": "Frame", "path": "Frame", "parent": ""},
            {"name": "Slide", "path": "Slide", "parent": "", "pos": [0, 0.03, 0.02]},
            {"name": "Sight", "path": "Slide/Sight", "parent": "Slide", "pos": [0, 0.045, 0.02], "item": True},
            {"name": "Slide", "path": "Slide#2", "parent": "", "active": False},
        ],
        "renderers": [
            {"path": "Frame", "file": "SamplePistol.0.itemmesh", "mesh": "SampleFrame", "vertices": 4, "triangles": 2,
             "submeshes": 1, "materials": ["SamplePistol"]},
            {"path": "Slide", "file": "SamplePistol.1.itemmesh", "mesh": "SampleSlide", "vertices": 4, "triangles": 2,
             "submeshes": 2, "materials": ["SamplePistol", "SampleMetal"]},
            {"path": "Slide/Sight", "file": "SamplePistol.2.itemmesh", "mesh": "SampleSight", "vertices": 3, "triangles": 1,
             "submeshes": 1, "materials": ["SampleSight"]},
        ],
        "materials": [
            {"name": "SamplePistol", "shader": "Shader Graphs/Footlong Standard", "texture": "SamplePistol_BC",
             "size": [2048, 2048], "baseMap": "SamplePistol.SamplePistol_BC.item.png", "color": [1, 1, 1, 1]},
            {"name": "SampleMetal", "shader": "Shader Graphs/Footlong Standard", "color": [0.2, 0.2, 0.2, 1]},
            {"name": "SampleSight", "shader": "Made/Up Lens", "texture": "SampleSight_BC", "size": [512, 512],
             "baseMap": "SamplePistol.SampleSight_BC.item.png"},
        ],
        "problems": [],
    })


def made_run():
    return dict({"format": "tubekit.itemsheet", "version": 1}, **HEAD, **{
        "asked": ["SamplePistol", "Nope"],
        "items": [{"id": "SamplePistol", "contentId": "extref://footlong.base/SamplePistol", "name": "Sample Pistol",
                   "file": "SamplePistol.item.json"}],
        "problems": ["Nope: the game has no item Nope"],
        "complete": True,
    })


FILES = sorted(["itemsheet.json", "SamplePistol.item.json"] + list(MESHES) + list(PICTURES))


def write_json(path, doc):
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(doc, f, indent=1)
        f.write("\n")


def make_vectors(folder):
    """writes the made-up vectors into the folder"""
    os.makedirs(folder, exist_ok=True)
    write_json(os.path.join(folder, "itemsheet.json"), made_run())
    write_json(os.path.join(folder, "SamplePistol.item.json"), made_item())
    for name, (p, uv, subs) in MESHES.items():
        with open(os.path.join(folder, name), "wb") as f:
            f.write(mesh_bytes(p, uv, subs))
    for name, px in PICTURES.items():
        with open(os.path.join(folder, name), "wb") as f:
            f.write(png(px))


if __name__ == "__main__":
    make_vectors(VECTORS)
    print("written: " + ", ".join(FILES))
    sys.exit(0)
