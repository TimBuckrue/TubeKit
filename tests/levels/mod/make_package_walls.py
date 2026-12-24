"""Writes the item package of the suite levels-walls (SelfTestLevelWalls.cs) for the Levels test mod:
tests\\levels\\mod\\package_walls, the sandbox level "Test Walls". Lanes side by side, each a steel plate that stays down
when hit behind a wall of one kind, so a hit on the plate says the shot got through the wall. Upright walls stand 4 m
out with the plate 6 m out. The chunks are 2 m square, with faces up:

    control       no wall
    front         a flat mesh of one face, shot on its face
    back          the same mesh turned round, shot on its back
    both          a flat mesh with faces both ways at the same place
    bothBulge     a terrain-like wall with faces both ways, 3 m wide with a gentle bulge, as the course stage's once was
    closedMesh    a closed box mesh, 2 cm thick
    box           a Box Collider of the same size, 2 cm thick
    chunkAbove    a chunk of one face 2 m over the plate, shot from above through it
    chunkBelow    a chunk of one face 1 m under the plate, which stands on a small shelf a clear meter above it, shot
                  from below through the chunk
    bothChunk     a chunk with faces both ways 2 m over the plate, shot from above through it

The second level, "Test Facing", is the suite levels-facing's: the game's 20 and 30 cm plates, its classic popper
(only NoReset in the game's content listing), mini popper, pepper popper, and mini pepper popper, placed as plain items,
each turned both ways.

The player starts behind the lanes and the VendO stands well to the side, so neither is in a line of fire.

    python tests\\levels\\mod\\make_package_walls.py
"""
import json
import os
import struct

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "package_walls")
PLATE = "extref://footlong.base/Item/Target_PopSteelPlate20cmNoReset"

# the lanes, as the suite names them: x of the lane
LANES = {"control": -14, "front": -10, "back": -6, "both": -2, "bothBulge": 2, "closedMesh": 6, "box": 10,
         "chunkAbove": 14, "chunkBelow": 18, "bothChunk": 22}
WALL_Z, PLATE_Z = 4.0, 6.0
CHUNK_ABOVE_Y, CHUNK_BELOW_Y, SHELF_Y, SHELF_Z = 2.0, 1.0, 2.0, 5.0


def sub(a, b):
    return [a[0] - b[0], a[1] - b[1], a[2] - b[2]]


def cross(a, b):
    return [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]]


def facing(pts, tri, n):
    """the triangle's corners in the order whose face (Unity's front) points along n"""
    a, b, c = (pts[i] for i in tri)
    d = cross(sub(b, a), sub(c, a))
    return list(tri) if d[0] * n[0] + d[1] * n[1] + d[2] * n[2] > 0 else [tri[0], tri[2], tri[1]]


def quad(pts, i, n):
    """two triangles of four corners i[0..3] in order round the quad, facing n"""
    return facing(pts, (i[0], i[1], i[2]), n) + facing(pts, (i[0], i[2], i[3]), n)


def flip(idx):
    """the same triangles turned the other way"""
    out = []
    for k in range(0, len(idx), 3):
        out += [idx[k], idx[k + 2], idx[k + 1]]
    return out


def mesh(mid, name, pts, idx):
    blob = b"".join(struct.pack("<3f", *p) for p in pts) + struct.pack("<%dH" % len(idx), *idx)
    blob += bytes((-len(blob)) % 16)
    lo = [min(p[k] for p in pts) for k in range(3)]
    hi = [max(p[k] for p in pts) for k in range(3)]
    return blob, {"id": mid, "name": name, "len": len(blob), "v": len(pts), "i": len(idx), "flags": 0, "sub": [[0, len(idx)]], "bounds": lo + hi}


def meshes():
    wall = [[-1, 0, 0], [1, 0, 0], [1, 2, 0], [-1, 2, 0]]
    front = quad(wall, (0, 1, 2, 3), [0, 0, -1])
    t = 0.01
    box = [[x, y, z] for x in (-1, 1) for y in (0, 2) for z in (-t, t)]

    def at(x, y, z):
        return box.index([x, y, z])
    faces = []
    for n, corners in (([0, 0, -1], [(-1, 0, -t), (1, 0, -t), (1, 2, -t), (-1, 2, -t)]), ([0, 0, 1], [(-1, 0, t), (1, 0, t), (1, 2, t), (-1, 2, t)]),
                       ([-1, 0, 0], [(-1, 0, -t), (-1, 0, t), (-1, 2, t), (-1, 2, -t)]), ([1, 0, 0], [(1, 0, -t), (1, 0, t), (1, 2, t), (1, 2, -t)]),
                       ([0, -1, 0], [(-1, 0, -t), (1, 0, -t), (1, 0, t), (-1, 0, t)]), ([0, 1, 0], [(-1, 2, -t), (1, 2, -t), (1, 2, t), (-1, 2, t)])):
        faces += quad(box, [at(*c) for c in corners], n)
    chunk = [[-1, 0, -1], [1, 0, -1], [1, 0, 1], [-1, 0, 1]]
    up = quad(chunk, (0, 1, 2, 3), [0, 1, 0])
    # the course stage's terrain wall, 3 m wide and 2.25 m high: 5 x 5 points with a gentle bulge toward the shooter
    bulge, bidx = [], []
    for j in range(5):
        for i in range(5):
            bulge.append([-1.5 + i * 0.75, j * 0.5625, -0.15 * (1 - abs(i - 2) / 2.0) * (1 - abs(j - 2) / 2.0)])
    for j in range(4):
        for i in range(4):
            a, b, c, d = j * 5 + i, j * 5 + i + 1, (j + 1) * 5 + i, (j + 1) * 5 + i + 1
            bidx += facing(bulge, (a, c, b), [0, 0, -1]) + facing(bulge, (b, c, d), [0, 0, -1])
    out, blobs, off = [], b"", 0
    for mid, name, pts, idx in ((0, "Front Face", wall, front), (1, "Both Faces", wall, front + flip(front)), (2, "Thin Box", box, faces),
                                (3, "Chunk", chunk, up), (4, "Both Faces Chunk", chunk, up + flip(up)), (5, "Both Faces Bulge", bulge, bidx + flip(bidx))):
        blob, m = mesh(mid, name, pts, idx)
        m["off"] = off
        off += len(blob)
        blobs += blob
        out.append(m)
    return blobs, out


def mesh_node(name, mesh_id, pos, turned=False):
    n = {"name": name, "mesh": mesh_id, "materials": ["Wall"], "pos": pos, "colliders": [{"shape": "mesh", "mesh": mesh_id}]}
    if turned:
        n["rot"] = [0, 1, 0, 0]
    return n


def level():
    L = LANES
    nodes = [
        {"name": "Floor", "primitive": "cube", "materials": ["Ground"], "pos": [4, -0.5, 0], "scale": [56, 1, 30], "colliders": [{"shape": "box", "size": [1, 1, 1]}]},
        mesh_node("Wall front", 0, [L["front"], 0, WALL_Z]),
        mesh_node("Wall back", 0, [L["back"], 0, WALL_Z], True),
        mesh_node("Wall both", 1, [L["both"], 0, WALL_Z]),
        mesh_node("Wall bothBulge", 5, [L["bothBulge"], 0, WALL_Z]),
        mesh_node("Wall closedMesh", 2, [L["closedMesh"], 0, WALL_Z]),
        {"name": "Wall box", "primitive": "cube", "materials": ["Wall"], "pos": [L["box"], 1, WALL_Z], "scale": [2, 2, 0.02], "colliders": [{"shape": "box", "size": [1, 1, 1]}]},
        mesh_node("Wall chunkAbove", 3, [L["chunkAbove"], CHUNK_ABOVE_Y, WALL_Z]),
        mesh_node("Wall chunkBelow", 3, [L["chunkBelow"], CHUNK_BELOW_Y, WALL_Z]),
        mesh_node("Wall bothChunk", 4, [L["bothChunk"], CHUNK_ABOVE_Y, WALL_Z]),
        # the shelf the chunkBelow plate stands on, behind the chunk's line of fire
        {"name": "Shelf chunkBelow", "primitive": "cube", "materials": ["Ground"], "pos": [L["chunkBelow"], SHELF_Y - 0.05, SHELF_Z + 0.1], "scale": [0.6, 0.1, 0.6], "colliders": [{"shape": "box", "size": [1, 1, 1]}]},
    ]
    spawns = []
    for lane, x in L.items():
        if lane in ("chunkAbove", "bothChunk"):
            pos = [x, 0, WALL_Z]
        elif lane == "chunkBelow":
            pos = [x, SHELF_Y, SHELF_Z]
        else:
            pos = [x, 0, PLATE_Z]
        # a plate stands with its back to a spawn's forward (CourseTargetKind's ItemTurn), so it is turned to the shooter
        spawns.append({"kind": "item", "id": PLATE, "pos": pos, "rot": [0, 1, 0, 0]})
    return {"id": "Walls", "name": "Test Walls", "description": "Walls of every kind of collider, each before a steel plate.",
            "spawn": {"pos": [4, 0, -8]}, "vendo": {"pos": [-22, 0, -8]}, "surface": "Concrete_Solid", "navigation": False,
            "spawns": spawns, "nodes": nodes}


# the suite levels-facing (SelfTestLevelFacing.cs): plain placed items of the game's steel, each kind twice, its local
# forward toward the shooter and away from it, 5 m out, the shooter at z 1
# the IDs as the game's content listing has them: the classic popper is there only as NoReset
FACING_ITEMS = ["Target_PopSteelPlate20cm", "Target_PopSteelPlate30cm", "Target_PopSteelClassicNoReset", "Target_PopSteelClassicMini", "Target_PopSteelPepper", "Target_PopSteelPepperMini"]


def facing_level():
    spawns = []
    for i, item in enumerate(FACING_ITEMS):
        for k, rot in enumerate(([0, 0, 0, 1], [0, 1, 0, 0])):
            # x -11 to 11, 2 m apart: rot [0,0,0,1] has the forward away from the shooter, [0,1,0,0] toward
            spawns.append({"kind": "item", "id": "extref://footlong.base/Item/" + item, "pos": [-11 + (i * 2 + k) * 2, 0, 5], "rot": rot})
    nodes = [{"name": "Floor", "primitive": "cube", "materials": ["Ground"], "pos": [0, -0.5, 0], "scale": [30, 1, 30], "colliders": [{"shape": "box", "size": [1, 1, 1]}]}]
    return {"id": "Facing", "name": "Test Facing", "description": "The game's steel placed as plain items, each kind turned both ways.",
            "spawn": {"pos": [0, 0, -3]}, "vendo": {"pos": [-12, 0, -3]}, "surface": "Concrete_Solid", "navigation": False,
            "spawns": spawns, "nodes": nodes}


def main():
    os.makedirs(OUT, exist_ok=True)
    blob, ms = meshes()
    items = {"format": "tubekit.items", "version": 1, "producer": "make_package_walls", "source": "TubeKit's level test",
             "materials": [{"id": "Ground", "color": [0.5, 0.5, 0.48], "roughness": 0.95}, {"id": "Wall", "color": [0.7, 0.6, 0.5], "roughness": 0.9}],
             "meshes": ms, "items": []}
    levels = {"format": "tubekit.levels", "version": 2, "producer": "make_package_walls", "levels": [level(), facing_level()]}
    for name, data in (("items.json", items), ("levels.json", levels)):
        with open(os.path.join(OUT, name), "w", encoding="utf-8", newline="\n") as f:
            json.dump(data, f, indent=1)
            f.write("\n")
    with open(os.path.join(OUT, "meshes.bin"), "wb") as f:
        f.write(blob)
    print("wrote", OUT)


if __name__ == "__main__":
    main()
