"""Writes the shared test vectors of the item package format (tests\\items\\vectors\\) and the in-game test mod's item
package (tests\\items\\mod\\items\\). Everything is made up here: a cube, a small rail block, flat textures, and a click.
Nothing comes from a game or a mod.

    python make_vectors.py          writes both (deterministic: the same files every time)

Each vector folder holds a package and expected.json:
    {"package": "ok", "items": [ids], "skipped": {key: path}, "warnings": N}
    and with format 8's skins also "skins": [ids], "skippedSkins": {key: path}
    {"package": "error", "errorPath": path}
A skip's reason must start with "<path>: ". Both readers (C# and tubekit_py.itempkg) must give exactly these results,
and the same text as each other.
"""
import json
import math
import os
import shutil
import struct
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
VECTORS = os.path.join(HERE, "vectors")
MOD_PACKAGE = os.path.join(HERE, "mod", "items")
# format 9: the in-game test of the materials' looks (SelfTestLooks.cs)
LOOKS_PACKAGE = os.path.join(HERE, "mod", "looks")
RAIL = "extref://footlong.base/1913Rail"


# ---------------------------------------------------------------------------------------------- files
def box_mesh(sx, sy, sz, cy=0.0):
    """a box of 24 vertices (normals, uv0) and 36 16-bit indices, in the mesh blob format; returns (blob, entry)"""
    faces = [((1, 0, 0), (0, 0, -1), (0, 1, 0)), ((-1, 0, 0), (0, 0, 1), (0, 1, 0)), ((0, 1, 0), (1, 0, 0), (0, 0, -1)),
             ((0, -1, 0), (1, 0, 0), (0, 0, 1)), ((0, 0, 1), (1, 0, 0), (0, 1, 0)), ((0, 0, -1), (-1, 0, 0), (0, 1, 0))]
    hx, hy, hz = sx / 2, sy / 2, sz / 2
    pos, nrm, uv, idx = [], [], [], []
    for n, u, v in faces:
        base = len(pos)
        for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            p = [n[k] + a * u[k] + b * v[k] for k in range(3)]
            pos.append((p[0] * hx, p[1] * hy + cy, p[2] * hz))
            nrm.append(n)
            uv.append(((a + 1) / 2, (b + 1) / 2))
        # wound so the face's front is its outside: Unity's front is the side cross(b - a, c - a) points to, and here
        # u x v = n, so the corners in the order they were made (0, 1, 2, 3) face out. The quad below agrees with this.
        idx += [base, base + 1, base + 2, base, base + 2, base + 3]
    out = b"".join(struct.pack("<3f", *p) for p in pos)
    out += b"".join(struct.pack("<4b", int(n[0] * 127), int(n[1] * 127), int(n[2] * 127), 0) for n in nrm)
    out += b"".join(struct.pack("<2f", *t) for t in uv)
    out += b"".join(struct.pack("<H", i) for i in idx)
    while len(out) % 4:
        out += b"\0"
    entry = {"v": len(pos), "i": len(idx), "flags": 1 | 4, "sub": [[0, len(idx)]],
             "bounds": [-hx, cy - hy, -hz, hx, cy + hy, hz]}
    return out, entry


def quad_mesh(sx, sy, colors=None, full=False):
    """format 9: a quad facing -z (normals, uv0, and with colors a color per vertex), 4 vertices and 6 16-bit indices;
    colors(x, y) gives a vertex's RGBA bytes from its position. full: tangents and uv1 too, as a model's mesh has them.
    Returns (blob, entry)"""
    hx, hy = sx / 2, sy / 2
    pos = [(a * -hx, b * hy, 0.0) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    uv = [((a + 1) / 2, (b + 1) / 2) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    # clockwise seen from -z, the side it faces: Unity's front
    idx = [0, 1, 2, 0, 2, 3]
    out = b"".join(struct.pack("<3f", *p) for p in pos)
    out += b"".join(struct.pack("<4b", 0, 0, -127, 0) for _ in pos)
    if full:
        # u runs toward -x: the tangent is -x
        out += b"".join(struct.pack("<4b", -127, 0, 0, 127) for _ in pos)
    out += b"".join(struct.pack("<2f", *t) for t in uv)
    if full:
        out += b"".join(struct.pack("<2f", *t) for t in uv)
    if colors:
        out += b"".join(bytes(colors(p[0], p[1])) for p in pos)
    out += b"".join(struct.pack("<H", i) for i in idx)
    while len(out) % 4:
        out += b"\0"
    entry = {"v": 4, "i": 6, "flags": 1 | 4 | (32 if colors else 0) | (2 | 8 if full else 0), "sub": [[0, 6]], "bounds": [-hx, -hy, 0, hx, hy, 0]}
    return out, entry


def halves_mesh(sx, sy, left, right, full=False):
    """format 9: a quad facing -z of two halves with a hard edge between: its left half (x below 0) in one vertex color,
    its right half in another, the middle vertices doubled. full: tangents and uv1 too. Returns (blob, entry)"""
    hx, hy = sx / 2, sy / 2
    pos, cols, uv = [], [], []
    for x0, x1, c in ((-hx, 0.0, left), (0.0, hx, right)):
        for x, y in ((x1, -hy), (x0, -hy), (x0, hy), (x1, hy)):
            pos.append((x, y, 0.0))
            cols.append(c)
            uv.append(((hx - x) / sx, (y + hy) / sy))
    idx = [0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7]
    out = b"".join(struct.pack("<3f", *p) for p in pos)
    out += b"".join(struct.pack("<4b", 0, 0, -127, 0) for _ in pos)
    if full:
        out += b"".join(struct.pack("<4b", -127, 0, 0, 127) for _ in pos)
    out += b"".join(struct.pack("<2f", *t) for t in uv)
    if full:
        out += b"".join(struct.pack("<2f", *t) for t in uv)
    out += b"".join(bytes(c) for c in cols)
    out += b"".join(struct.pack("<H", i) for i in idx)
    while len(out) % 4:
        out += b"\0"
    entry = {"v": 8, "i": 12, "flags": 1 | 4 | 32 | (2 | 8 if full else 0), "sub": [[0, 12]], "bounds": [-hx, -hy, 0, hx, hy, 0]}
    return out, entry


def pack_meshes(meshes):
    """meshes: list of (id, name, blob, entry); returns (meshes.bin bytes, entries), each blob 16-byte aligned"""
    data, entries = b"", []
    for mid, name, blob, e in meshes:
        while len(data) % 16:
            data += b"\0"
        d = dict(id=mid, name=name, off=len(data), len=len(blob))
        d.update(e)
        entries.append(d)
        data += blob
    return data, entries


def texture(rgba, linear=False, size=4):
    """an F45T texture: RGBA32 (Unity format 4), one mip; header magic, version, flags, width, height, format, mips, length"""
    px = bytes(rgba) * (size * size)
    return b"F45T" + struct.pack("<HHIIIII", 1, 1 if linear else 0, size, size, 4, 1, len(px)) + px


def wav(samples, rate=22050, bits=16, channels=1, fmt=1, extensible=False):
    """a RIFF WAV from floats -1..1"""
    if bits == 8:
        body = bytes(max(0, min(255, int(round(s * 127 + 128)))) for s in samples)
    elif bits == 16:
        body = b"".join(struct.pack("<h", max(-32768, min(32767, int(round(s * 32767))))) for s in samples)
    elif bits == 24:
        body = b"".join(struct.pack("<i", max(-8388608, min(8388607, int(round(s * 8388607)))))[:3] for s in samples)
    elif fmt == 3:
        body = b"".join(struct.pack("<f", s) for s in samples)
    else:
        body = b"".join(struct.pack("<i", max(-2147483648, min(2147483647, int(round(s * 2147483647))))) for s in samples)
    block = channels * bits // 8
    if extensible:
        fmt_chunk = struct.pack("<HHIIHHHHI", 0xFFFE, channels, rate, rate * block, block, bits, 22, bits, 0) + struct.pack("<H", fmt) + b"\0" * 14
    else:
        fmt_chunk = struct.pack("<HHIIHH", fmt, channels, rate, rate * block, block, bits)
    chunks = b"fmt " + struct.pack("<I", len(fmt_chunk)) + fmt_chunk + b"data" + struct.pack("<I", len(body)) + body
    if len(body) % 2:
        chunks += b"\0"
    return b"RIFF" + struct.pack("<I", 4 + len(chunks)) + b"WAVE" + chunks


def click():
    """a short made-up click: a decaying 2 kHz tone, 60 ms"""
    rate = 22050
    return wav([math.sin(2 * math.pi * 2000 * t / rate) * math.exp(-t / 120.0) * 0.8 for t in range(int(rate * 0.06))], rate)


def png_gray(w=4, h=2):
    """a small gray PNG"""
    raw = b"".join(b"\0" + bytes([134, 134, 132]) * w for _ in range(h))

    def chunk(t, d):
        return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xffffffff)
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0)) + \
        chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")


def write(folder, name, data):
    p = os.path.join(folder, *name.split("/"))
    os.makedirs(os.path.dirname(p), exist_ok=True)
    with open(p, "wb") as f:
        f.write(data if isinstance(data, bytes) else data.encode("utf-8"))


def write_json(folder, name, obj):
    write(folder, name, json.dumps(obj, indent=2) + "\n")


# ---------------------------------------------------------------------------------------------- the two good items
def standard_files():
    cube, ce = box_mesh(0.1, 0.1, 0.1)
    rail, re_ = box_mesh(0.03, 0.03, 0.1, cy=0.015)
    bin_, entries = pack_meshes([(0, "Cube", cube, ce), (1, "RailBlock", rail, re_)])
    files = {"meshes.bin": bin_, "tex/gray.f45t": texture([150, 150, 150, 255]), "tex/flat_n.f45t": texture([128, 128, 128, 128], linear=True),
             "tex/orm.f45t": texture([255, 150, 200, 255], linear=True), "sfx/click.wav": click()}
    materials = [{"id": "Gray", "base": "tex/gray.f45t", "normal": "tex/flat_n.f45t", "packed": "tex/orm.f45t", "color": [1, 1, 1, 1]},
                 {"id": "Dark", "base": "tex/gray.f45t", "color": [0.3, 0.3, 0.32], "roughness": 0.4, "metal": 0.8},
                 {"id": "Glow", "color": [1, 0.93, 0.62, 1], "blend": "additive"}]
    return files, entries, materials


def light_item(iid="TestRailLight"):
    """a rail light as the original mod's flashlights: a lens glow (Unity's sphere) and a spot beam shown while the toggle is on"""
    it = rail_item(iid, icon=False)
    it["name"] = "Test Rail Light"
    it["nodes"].append({"name": "Lens", "parent": "Body", "primitive": "sphere", "materials": ["Glow"], "pos": [0, 0.015, 0.052],
                        "scale": [0.02, 0.02, 0.006], "showWhen": "Light"})
    it["nodes"].append({"name": "Beam", "parent": "Body", "pos": [0, 0.015, 0.055], "showWhen": "Light",
                        "light": {"type": "spot", "color": [4.5, 4.5, 4.5], "intensity": 1.0, "range": 150, "spotAngle": 40, "innerAngle": 35.2}})
    it["toggles"] = [{"name": "Light", "button": "secondary", "on": False, "whileAttached": True, "maxPress": 0.6, "soundOn": "click", "soundOff": "click"}]
    it["vendo"]["name"] = "Test Rail Light"
    it["vendo"]["description"] = "A made-up rail light for TubeKit's tests."
    return it


def cube_item(iid="TestCube", vendo=True):
    it = {"id": iid, "kind": "prop", "name": "Test Cube", "mass": 0.5, "drag": 0.05,
          "nodes": [{"name": "Body", "mesh": 0, "materials": ["Gray"],
                     "colliders": [{"shape": "box", "size": [0.1, 0.1, 0.1], "surface": "WoodSpruce_48mm"}]}],
          "grab": {"distance": True, "points": [{"name": "Grip", "node": "Body", "copyFrom": "LootItem_JuiceGlass", "pos": [0, 0, 0]}]},
          "sounds": {"impact": "click"}}
    if vendo:
        it["vendo"] = {"name": "Test Cube", "type": "misc", "folders": ["path:Tools and Toys/TubeKit Tests", "game:ToolsAndToys"],
                       "description": "A made-up cube for TubeKit's tests."}
    return it


def rail_item(iid="TestRailBlock", icon=True):
    it = {"id": iid, "kind": "attachment", "name": "Test Rail Block", "mass": 0.2, "drag": 0.1, "angularDrag": 0.05,
          "nodes": [{"name": "Body", "mesh": 1, "materials": ["Dark"], "castShadows": False,
                     "colliders": [{"shape": "box", "center": [0, 0.015, 0], "size": [0.03, 0.03, 0.1], "surface": "MildSteel_10mm"}]},
                    {"name": "RailPoint", "role": "attachPoint"},
                    {"name": "Sensor", "role": "mountTrigger", "pos": [0, 0.005, 0],
                     "colliders": [{"shape": "box", "size": [0.03, 0.02, 0.1]}]},
                    {"name": "Front", "parent": "Body", "role": "muzzle", "pos": [0, 0.015, 0.05]}],
          "grab": {"distance": True, "twoHanded": False,
                   "points": [{"name": "Grip", "node": "Body", "copyFrom": "Laser_Nstar", "copyPoint": "_MainGrip",
                               "pos": [0, 0.03, -0.03], "rot": [0.38268343, 0, 0, 0.92387953]}]},
          "attachment": {"kind": "laserlight", "mounts": [RAIL], "railFootprint": [-0.05, 0.05], "railSoundsFrom": "Laser_Nstar"},
          "sounds": {"attach": "click", "detach": "click"},
          "vendo": {"name": "Test Rail Block", "type": "attachment", "folders": ["item:Laser_Nstar", "game:ToolsAndToys"],
                    "description": "A made-up rail block for TubeKit's tests.", "related": ["Laser_Nstar"]}}
    if icon:
        it["vendo"]["icon"] = "icons/TestRailBlock.png"
    return it


def doc(items, materials=None, meshes=None, sounds=None, **top):
    d = {"format": "tubekit.items", "version": 1, "producer": "make_vectors.py", "source": "made up for TubeKit's tests"}
    d.update(top)
    d["materials"] = materials or []
    d["meshes"] = meshes or []
    d["sounds"] = sounds if sounds is not None else [{"id": "click", "file": "sfx/click.wav"}]
    d["items"] = items
    return d


def vector(name, d, expected, files=None, raw=None):
    folder = os.path.join(VECTORS, name)
    for n, data in (files or {}).items():
        write(folder, n, data)
    if raw is not None:
        write(folder, "items.json", raw)
    else:
        write_json(folder, "items.json", d)
    write_json(folder, "expected.json", expected)


def ok(items, skipped=None, warnings=0):
    return {"package": "ok", "items": items, "skipped": skipped or {}, "warnings": warnings}


def err(path):
    return {"package": "error", "errorPath": path}


# ---------------------------------------------------------------------------------------------- package vectors
def make_vectors():
    if os.path.isdir(VECTORS):
        shutil.rmtree(VECTORS)
    files, meshes, mats = standard_files()
    icon = {"icons/TestRailBlock.png": png_gray()}

    vector("ok_prop_cube", doc([cube_item()], mats, meshes), ok(["TestCube"]), files)
    vector("ok_rail_attachment", doc([rail_item()], mats, meshes), ok(["TestRailBlock"]), dict(files, **icon))
    vector("ok_rail_light", doc([light_item()], mats, meshes), ok(["TestRailLight"]), files)
    # a newer format: unknown kinds skipped, unknown fields ignored (the caliber no item uses: 2 warnings)
    newer = doc([cube_item("Box1", vendo=False),
                 {"id": "Thing", "kind": "hologram_v10", "name": "Thing"}],
                mats, meshes, version=11, minReader=2, definitions=[{"kind": "caliber", "id": "x", "name": "X", "template": "RoundType_9x19mmParabellum",
                                                                    "futureDefinitionField": True}], futureField={"a": 1})
    newer["items"][0]["futureItemField"] = [1, 2, 3]
    vector("ok_newer_version", newer, ok(["Box1"], {"Thing": "kind"}, warnings=2), files)
    # warnings: each ignored, the item still read
    w = cube_item("Warned", vendo=True)
    w["nodes"].append({"name": "Odd", "role": "laserBeam"})
    w["nodes"].append({"name": "Empty", "materials": ["Gray"]})
    w["attachment"] = {"kind": "other"}
    w["sounds"]["squeak"] = "click"
    w["vendo"]["icon"] = "icons/missing.png"
    vector("ok_warnings", doc([w], mats, meshes), ok(["Warned"], warnings=5), files)
    # the smallest props: no meshes, materials, or sounds; grab null
    vector("ok_minimal", {"format": "tubekit.items", "version": 1,
                          "items": [{"id": "Plain", "kind": "prop", "name": "Plain", "nodes": [{"name": "Box", "colliders": [{"shape": "box", "size": [0.2, 0.2, 0.2]}]}]},
                                    {"id": "Fixed", "kind": "prop", "name": "Fixed", "grab": None, "kinematic": True, "mass": 2.0,
                                     "nodes": [{"name": "Ball", "colliders": [{"shape": "sphere", "radius": 0.1}, {"shape": "capsule", "radius": 0.05, "height": 0.3, "axis": 2}]}]}]},
           ok(["Plain", "Fixed"]))

    # package-level mistakes
    base = doc([cube_item()], mats, meshes)
    good = json.dumps(base)
    vector("err_not_json", None, err("json"), files, raw=good[:-1] + ",}")
    vector("err_duplicate_key", None, err("json"), files, raw='{"format": "tubekit.items", "format": "tubekit.items", "version": 1, "items": []}')
    vector("err_nan", None, err("json"), files, raw='{"format": "tubekit.items", "version": 1, "items": [], "x": NaN}')
    vector("err_not_object", None, err("json"), files, raw="[1, 2]")
    vector("err_format_name", dict(base, format="tubekit.item"), err("format"), files)
    nov = dict(base)
    del nov["version"]
    vector("err_version_missing", nov, err("version"), files)
    vector("err_version_fraction", dict(base, version=1.5), err("version"), files)
    vector("err_min_reader", dict(base, version=11, minReader=11), err("minReader"), files)
    vector("err_items_not_list", dict(base, items={"a": 1}), err("items"), files)
    noitems = dict(base)
    del noitems["items"]
    vector("err_items_missing", noitems, err("items"), files)

    def mesh_case(name, path, **change):
        m = [dict(x) for x in meshes]
        m[0].update(change)
        vector(name, doc([cube_item()], mats, m), err(path), files)
    mesh_case("err_mesh_sub_count", "meshes[0].sub[0]", sub=[[0, 35]])
    mesh_case("err_mesh_sub_past", "meshes[0].sub[0]", sub=[[3, 36]])
    mesh_case("err_mesh_len_short", "meshes[0].len", len=100)
    mesh_case("err_mesh_skinned", "meshes[0].flags", flags=5 | 128)
    mesh_case("err_mesh_off_align", "meshes[0].off", off=8)
    mesh_case("err_mesh_bounds", "meshes[0].bounds", bounds=[0, 0, 0, -1, 1, 1])
    mesh_case("err_mesh_many_vertices", "meshes[0].v", v=70000)
    m2 = [dict(x) for x in meshes]
    m2[1]["off"] = 4096
    vector("err_mesh_past_end", doc([cube_item()], mats, m2), err("meshes[1].len"), files)
    m3 = [dict(x) for x in meshes]
    m3[1]["id"] = 0
    vector("err_mesh_dup_id", doc([cube_item()], mats, m3), err("meshes[1].id"), files)
    vector("err_material_dup_id", doc([cube_item()], mats + [dict(mats[0])], meshes), err("materials[%d].id" % len(mats)), files)
    vector("err_material_bad_path", doc([cube_item()], [dict(mats[0], base="../gray.f45t"), mats[1]], meshes), err("materials[0].base"), files)
    vector("err_material_backslash", doc([cube_item()], [dict(mats[0], base="tex\\gray.f45t"), mats[1]], meshes), err("materials[0].base"), files)
    vector("err_material_ext", doc([cube_item()], [dict(mats[0], base="tex/gray.png"), mats[1]], meshes), err("materials[0].base"), files)
    vector("err_material_roughness", doc([cube_item()], [dict(mats[0], roughness=1.5), mats[1]], meshes), err("materials[0].roughness"), files)
    vector("err_material_color", doc([cube_item()], [dict(mats[0], color=[1, 1]), mats[1]], meshes), err("materials[0].color"), files)
    vector("err_material_blend", doc([cube_item()], [dict(mats[0], blend="glass"), mats[1]], meshes), err("materials[0].blend"), files)
    make_material_nine_vectors(files, meshes, mats)
    vector("err_sound_ext", doc([cube_item()], mats, meshes, sounds=[{"id": "click", "file": "sfx/click.mp3"}]), err("sounds[0].file"), files)
    vector("err_sound_no_file", doc([cube_item()], mats, meshes, sounds=[{"id": "click"}]), err("sounds[0].file"), files)

    # item mistakes, one each, in one package: each skipped with its path, the good one read
    def item(iid, change=None, remove=(), rail=False, lit=False):
        it = json.loads(json.dumps(light_item(iid) if lit else rail_item(iid, icon=False) if rail else cube_item(iid)))
        for k in remove:
            del it[k]
        if change:
            change(it)
        return it

    def node0(**c):
        return lambda it: it["nodes"][0].update(c)

    def col0(**c):
        return lambda it: it["nodes"][0]["colliders"][0].update(c)

    def gp0(**c):
        return lambda it: it["grab"]["points"][0].update(c)

    def att(**c):
        return lambda it: it["attachment"].update(c)

    cases = [
        (item("NoName", remove=["name"]), "NoName", "name"),
        (item("KindNumber", lambda it: it.update(kind=5)), "KindNumber", "kind"),
        (item("NoKind", remove=["kind"]), "NoKind", "kind"),
        (item("NoNodes", remove=["nodes"]), "NoNodes", "nodes"),
        (item("EmptyNodes", lambda it: it.update(nodes=[])), "EmptyNodes", "nodes"),
        (item("DupNode", lambda it: it["nodes"].append({"name": "Body"})), "DupNode", "nodes[1].name"),
        (item("BadParent", node0(parent="Nowhere")), "BadParent", "nodes[0].parent"),
        (item("Loop", lambda it: it.update(nodes=[{"name": "A", "parent": "B"}, {"name": "B", "parent": "A"}])), "Loop", "nodes[0].parent"),
        (item("SelfParent", node0(parent="Body")), "SelfParent", "nodes[0].parent"),
        (item("BadRot", node0(rot=[0, 0])), "BadRot", "nodes[0].rot"),
        (item("LongRot", node0(rot=[0, 0, 0, 2])), "LongRot", "nodes[0].rot"),
        (item("ZeroScale", node0(scale=[1, 0, 1])), "ZeroScale", "nodes[0].scale"),
        (item("UnknownMesh", node0(mesh=9)), "UnknownMesh", "nodes[0].mesh"),
        (item("MatCount", node0(materials=["Gray", "Dark"])), "MatCount", "nodes[0].materials"),
        (item("UnknownMat", node0(materials=["Chrome"])), "UnknownMat", "nodes[0].materials[0]"),
        (item("MeshNoMats", lambda it: it["nodes"][0].pop("materials")), "MeshNoMats", "nodes[0].materials"),
        (item("BoxNoSize", lambda it: it["nodes"][0]["colliders"][0].pop("size")), "BoxNoSize", "nodes[0].colliders[0].size"),
        (item("BoxNegSize", col0(size=[0.1, -0.1, 0.1])), "BoxNegSize", "nodes[0].colliders[0].size"),
        (item("SphereNoRadius", col0(shape="sphere")), "SphereNoRadius", "nodes[0].colliders[0].radius"),
        (item("CapsuleAxis", col0(shape="capsule", radius=0.1, height=0.2, axis=3)), "CapsuleAxis", "nodes[0].colliders[0].axis"),
        (item("BadShape", col0(shape="cone")), "BadShape", "nodes[0].colliders[0].shape"),
        (item("ConvexNoMesh", col0(shape="convexMesh")), "ConvexNoMesh", "nodes[0].colliders[0].mesh"),
        (item("EmptySurface", col0(surface="")), "EmptySurface", "nodes[0].colliders[0].surface"),
        (item("PropAttachPoint", lambda it: it["nodes"].append({"name": "P", "role": "attachPoint"})), "PropAttachPoint", "nodes[1].role"),
        (item("TwoAttachPoints", lambda it: it["nodes"].append({"name": "P2", "role": "attachPoint"}), rail=True), "TwoAttachPoints", "nodes[4].role"),
        (item("TriggerNoBox", lambda it: it["nodes"][2].update(colliders=[{"shape": "sphere", "radius": 0.01}]), rail=True), "TriggerNoBox", "nodes[2].colliders"),
        (item("AttachmentMissing", lambda it: it.pop("attachment"), rail=True), "AttachmentMissing", "attachment"),
        (item("BadMount", att(mounts=["1913Rail"]), rail=True), "BadMount", "attachment.mounts[0]"),
        (item("EmptyMounts", att(mounts=[]), rail=True), "EmptyMounts", "attachment.mounts"),
        (item("Footprint", att(railFootprint=[0.05, -0.05]), rail=True), "Footprint", "attachment.railFootprint"),
        (item("BadAttKind", att(kind="scope"), rail=True), "BadAttKind", "attachment.kind"),
        (item("GrabNoCopyFrom", lambda it: it["grab"]["points"][0].pop("copyFrom")), "GrabNoCopyFrom", "grab.points[0].copyFrom"),
        (item("GrabBadNode", gp0(node="Handle")), "GrabBadNode", "grab.points[0].node"),
        (item("EdgeNoLength", gp0(shape="edge")), "EdgeNoLength", "grab.points[0].edgeLength"),
        (item("GrabDupName", lambda it: it["grab"]["points"].append(dict(it["grab"]["points"][0]))), "GrabDupName", "grab.points[1].name"),
        (item("BadHands", gp0(hands="both hands")), "BadHands", "grab.points[0].hands"),
        (item("CopiesTooMany", gp0(copiesAround=65)), "CopiesTooMany", "grab.points[0].copiesAround"),
        (item("ZeroAxis", gp0(copiesAxis=[0, 0, 0])), "ZeroAxis", "grab.points[0].copiesAxis"),
        (item("GrabNotObject", lambda it: it.update(grab=[1])), "GrabNotObject", "grab"),
        (item("MassZero", lambda it: it.update(mass=0)), "MassZero", "mass"),
        (item("MassText", lambda it: it.update(mass="1 kg")), "MassText", "mass"),
        (item("NegDrag", lambda it: it.update(drag=-1)), "NegDrag", "drag"),
        (item("GravityText", lambda it: it.update(gravity="yes")), "GravityText", "gravity"),
        (item("BadContentId", lambda it: it.update(contentId="mymod/Item/x")), "BadContentId", "contentId"),
        (item("UnknownSound", lambda it: it.update(sounds={"impact": "bang"})), "UnknownSound", "sounds.impact"),
        (item("BadVendoType", lambda it: it["vendo"].update(type="gadget")), "BadVendoType", "vendo.type"),
        (item("BadFolder", lambda it: it["vendo"].update(folders=["Tools"])), "BadFolder", "vendo.folders[0]"),
        (item("PipeFolder", lambda it: it["vendo"].update(folders=["game:A|game:B"])), "PipeFolder", "vendo.folders[0]"),
        (item("BadRelated", lambda it: it["vendo"].update(related=["Laser Nstar"])), "BadRelated", "vendo.related[0]"),
        (item("EmptyVendoName", lambda it: it["vendo"].update(name="")), "EmptyVendoName", "vendo.name"),
        (item("BadIconPath", lambda it: it["vendo"].update(icon="C:/x.png")), "BadIconPath", "vendo.icon"),
        (item("MissingTexture", node0(materials=["Missing"])), "MissingTexture", "nodes[0].materials[0]"),
        # lights, toggles, and primitives
        (item("LightNoType", lambda it: it["nodes"][5]["light"].pop("type"), lit=True), "LightNoType", "nodes[5].light.type"),
        (item("BadLightType", lambda it: it["nodes"][5]["light"].update(type="area"), lit=True), "BadLightType", "nodes[5].light.type"),
        (item("InnerTooWide", lambda it: it["nodes"][5]["light"].update(innerAngle=50), lit=True), "InnerTooWide", "nodes[5].light.innerAngle"),
        (item("SpotTooWide", lambda it: it["nodes"][5]["light"].update(spotAngle=180), lit=True), "SpotTooWide", "nodes[5].light.spotAngle"),
        (item("RangeZero", lambda it: it["nodes"][5]["light"].update(range=0), lit=True), "RangeZero", "nodes[5].light.range"),
        (item("LightColor", lambda it: it["nodes"][5]["light"].update(color=[1, -1, 1]), lit=True), "LightColor", "nodes[5].light.color"),
        (item("ShowWhenUnknown", lambda it: it["nodes"][4].update(showWhen="Laser"), lit=True), "ShowWhenUnknown", "nodes[4].showWhen"),
        (item("PrimitiveAndMesh", lambda it: it["nodes"][4].update(mesh=0), lit=True), "PrimitiveAndMesh", "nodes[4].primitive"),
        (item("PrimitiveNoMats", lambda it: it["nodes"][4].pop("materials"), lit=True), "PrimitiveNoMats", "nodes[4].materials"),
        (item("PrimitiveTwoMats", lambda it: it["nodes"][4].update(materials=["Glow", "Dark"]), lit=True), "PrimitiveTwoMats", "nodes[4].materials"),
        (item("BadPrimitive", lambda it: it["nodes"][4].update(primitive="torus"), lit=True), "BadPrimitive", "nodes[4].primitive"),
        (item("DupToggle", lambda it: it["toggles"].append({"name": "Light"}), lit=True), "DupToggle", "toggles[1].name"),
        (item("ToggleNoName", lambda it: it["toggles"][0].pop("name"), lit=True), "ToggleNoName", "toggles[0].name"),
        (item("ToggleSound", lambda it: it["toggles"][0].update(soundOn="beep"), lit=True), "ToggleSound", "toggles[0].soundOn"),
        (item("BadButton", lambda it: it["toggles"][0].update(button="grip"), lit=True), "BadButton", "toggles[0].button"),
        (item("MaxPressZero", lambda it: it["toggles"][0].update(maxPress=0), lit=True), "MaxPressZero", "toggles[0].maxPress"),
    ]
    items, skipped = [cube_item("Fine")], {}
    for it, key, path in cases:
        items.append(it)
        skipped[key] = path
    # no usable id, a duplicate id, and an item that is not an object: skipped as items[N]
    items.append(dict(cube_item("x"), id="has space"))
    skipped["items[%d]" % (len(items) - 1)] = "id"
    items.append(cube_item("Fine"))
    skipped["items[%d]" % (len(items) - 1)] = "id"
    items.append(42)
    skipped["items[%d]" % (len(items) - 1)] = "item"
    mats2 = mats + [{"id": "Missing", "base": "tex/not_there.f45t"}]
    vector("items_mistakes", doc(items, mats2, meshes), ok(["Fine"], skipped), files)
    # a missing meshes.bin: items with a mesh skipped, the rest read
    nobin = {k: v for k, v in files.items() if k != "meshes.bin"}
    plain = {"id": "NoMesh", "kind": "prop", "name": "No Mesh", "nodes": [{"name": "B", "colliders": [{"shape": "box", "size": [0.1, 0.1, 0.1]}]}]}
    vector("missing_meshes_bin", doc([cube_item(), plain], mats, meshes), ok(["NoMesh"], {"TestCube": "nodes[0].mesh"}), nobin)
    # a missing sound: the item that plays it skipped
    nosfx = {k: v for k, v in files.items() if k != "sfx/click.wav"}
    vector("missing_sound", doc([cube_item()], mats, meshes), ok([], {"TestCube": "sounds.impact"}), nosfx)
    make_template_vectors()
    make_hand_vectors()
    make_step_rail_vectors()
    make_fore_grip_vectors()
    make_hub_vectors()
    make_part_vectors()
    make_glove_vectors()
    make_skin_vectors()
    make_muzzle_vectors()
    make_hands_vectors()
    make_motion_vectors()
    make_top_lean_vectors()
    make_melee_vectors()
    make_muzzle_device_vectors()


# ---------------------------------------------------------------------------------------------- format 10: muzzle devices
def device_item(iid="TestHider"):
    """every field of a muzzle device: a body of its own, the muzzle and a rail moved, a rail of its own, and the
    suppression values"""
    return {"id": iid, "kind": "muzzleDevice", "name": "Test Hider", "mass": 0.08,
            "nodes": [{"name": "Body", "mesh": 4, "materials": ["Steel"], "scale": [0.3, 0.2, 0.3],
                       "colliders": [{"shape": "box", "size": [0.025, 0.025, 0.06]}]},
                      {"name": "Muzzle", "pos": [0, 0, 0.06]},
                      {"name": "QD", "pos": [0, 0, 0.002]},
                      {"name": "TopRail", "pos": [0, 0.014, 0.03], "mount": {"length": 0.04}}],
            "muzzleDevice": {"template": "MuzzleDevice_A2FlashHider", "hideTemplate": "all", "colliders": "nodes",
                             "points": {"muzzle": "Muzzle", "rail:_QDMount": "QD"},
                             "suppressed": False, "flashSuppression": 0.8, "smokeSuppression": 0.2, "inaccuracyMOA": 0.5},
            "vendo": {"name": "Test Hider", "description": "A made-up flash hider for TubeKit's tests."},
            "hub": {"price": {"meat": 10}, "unlockLevel": 1}}


def make_muzzle_device_vectors():
    files, meshes, mats = template_files()

    def v10(name, items, expected, version=10):
        vector(name, doc(items, mats, meshes, version=version), expected, files)

    least = {"id": "PlainCan", "kind": "muzzleDevice", "name": "Plain Can", "nodes": [{"name": "Tube", "mesh": 4, "materials": ["Steel"]}],
             "muzzleDevice": {"template": "Suppressor_Magma45"}}
    v10("ok_muzzle_device", [device_item(), least], ok(["TestHider", "PlainCan"]))
    # in a package of version 9: skipped, the other kinds read
    v10("muzzle_device_in_version_9", [least, cube_item()], ok(["TestCube"], {"PlainCan": "kind"}), version=9)
    # each ignored with a warning, the item read: a field a muzzle device does not use, an unknown point, and a laser
    loud = device_item("LoudHider")
    loud["drag"] = 0.1
    loud["muzzleDevice"]["points"]["tip"] = "Muzzle"
    loud["nodes"].append({"name": "Beam", "laser": {}})
    v10("muzzle_device_warnings", [loud], ok(["LoudHider"], warnings=3))

    def md(**c):
        def f(iid):
            it = device_item(iid)
            for k, val in c.items():
                if val is _REMOVE:
                    it["muzzleDevice"].pop(k)
                else:
                    it["muzzleDevice"][k] = val
            return it
        return f
    cases = [
        ("NoDevice", lambda iid: {k: v for k, v in device_item(iid).items() if k != "muzzleDevice"}, "muzzleDevice"),
        ("NoTemplate", md(template=_REMOVE), "muzzleDevice.template"),
        ("HideWord", md(hideTemplate="bound"), "muzzleDevice.hideTemplate"),
        ("CollidersWord", md(colliders="both"), "muzzleDevice.colliders"),
        ("SuppressedText", md(suppressed="yes"), "muzzleDevice.suppressed"),
        ("FlashAbove", md(flashSuppression=1.5), "muzzleDevice.flashSuppression"),
        ("SmokeBelow", md(smokeSuppression=-0.1), "muzzleDevice.smokeSuppression"),
        ("InaccuracyBelow", md(inaccuracyMOA=-1), "muzzleDevice.inaccuracyMOA"),
        ("PointsText", md(points="Muzzle"), "muzzleDevice.points"),
        ("MuzzleNode", md(points={"muzzle": "Nowhere"}), "muzzleDevice.points.muzzle"),
        ("RailNumber", md(points={"rail:_QDMount": 3}), "muzzleDevice.points.rail:_QDMount"),
    ]
    items, skipped = [device_item("FineHider")], {}
    for key, make, path in cases:
        items.append(make(key))
        skipped[key] = path
    v10("muzzle_device_mistakes", items, ok(["FineHider"], skipped))


# ---------------------------------------------------------------------------------------------- format 10: melee
MELEE_TEMPLATE = "KitchenKnife"


def melee_item(iid="TestKnife"):
    """every field of a melee weapon: a handle and a blade of its own with colliders, the blade's frame, size, and
    colliders, the blunt damage, the grip, the VendO, and the Hub"""
    return {"id": iid, "kind": "melee", "name": "Test Knife", "mass": 0.25,
            "nodes": [{"name": "Handle", "mesh": 4, "materials": ["Polymer"], "scale": [0.6, 0.3, 0.6],
                       "colliders": [{"shape": "box", "size": [0.02, 0.025, 0.11]}]},
                      {"name": "Blade", "pos": [0, 0, 0.06]},
                      {"name": "Edge", "parent": "Blade", "mesh": 5, "materials": ["Steel"], "pos": [0, 0, 0.07],
                       "colliders": [{"shape": "box", "size": [0.003, 0.03, 0.14]}]},
                      {"name": "Grip", "pos": [0, 0, -0.02]}],
            "melee": {"template": MELEE_TEMPLATE, "hideTemplate": "all", "colliders": "nodes", "bluntDamage": 0.5,
                      "blades": [{"index": 0, "node": "Blade", "length": 0.14, "width": 0.03, "sharpness": 1.2, "colliders": "Edge"}],
                      "points": {"grip": "Grip"}},
            "vendo": {"name": "Test Knife", "description": "A made-up knife for TubeKit's tests."},
            "hub": {"price": {"meat": 15}, "unlockLevel": 1}}


def make_melee_vectors():
    files, meshes, mats = template_files()

    def v10(name, items, expected, version=10):
        vector(name, doc(items, mats, meshes, version=version), expected, files)

    least = {"id": "PlainClub", "kind": "melee", "name": "Plain Club", "nodes": [{"name": "Body", "mesh": 4, "materials": ["Polymer"]}],
             "melee": {"template": "Crowbar"}}
    # the template's colliders: a blade binding with no colliders node, and two blades
    two = {"id": "TwoBlades", "kind": "melee", "name": "Two Blades", "nodes": [{"name": "Top"}, {"name": "Bottom"}],
           "melee": {"template": "Crowbar", "colliders": "template", "blades": [{"index": 1, "node": "Bottom"}, {"index": 0, "node": "Top", "length": 0.05}]}}
    v10("ok_melee", [melee_item(), least, two], ok(["TestKnife", "PlainClub", "TwoBlades"]))
    # in a package of version 9: skipped, the other kinds read
    v10("melee_in_version_9", [least, cube_item()], ok(["TestCube"], {"PlainClub": "kind"}), version=9)
    # each ignored with a warning, the item read: fields a melee weapon does not use, an unknown point, and a blade's
    # colliders while the item keeps its template's
    loud = melee_item("LoudKnife")
    loud.update({"drag": 0.1, "grab": None})
    loud["melee"]["colliders"] = "template"
    loud["melee"]["points"]["tip"] = "Edge"
    v10("melee_warnings", [loud], ok(["LoudKnife"], warnings=3))

    def mm(**c):
        def f(iid):
            it = melee_item(iid)
            for k, val in c.items():
                if val is _REMOVE:
                    it["melee"].pop(k)
                else:
                    it["melee"][k] = val
            return it
        return f

    def bl(**c):
        def f(iid):
            it = melee_item(iid)
            for k, val in c.items():
                if val is _REMOVE:
                    it["melee"]["blades"][0].pop(k)
                else:
                    it["melee"]["blades"][0][k] = val
            return it
        return f
    cases = [
        ("NoMelee", lambda iid: {k: v for k, v in melee_item(iid).items() if k != "melee"}, "melee"),
        ("NoTemplate", mm(template=_REMOVE), "melee.template"),
        ("HideWord", mm(hideTemplate="bound"), "melee.hideTemplate"),
        ("CollidersWord", mm(colliders="both"), "melee.colliders"),
        ("BluntBelow", mm(bluntDamage=-1), "melee.bluntDamage"),
        ("GripNode", mm(points={"grip": "Nowhere"}), "melee.points.grip"),
        ("BladesText", mm(blades="all"), "melee.blades"),
        ("NoIndex", bl(index=_REMOVE), "melee.blades[0].index"),
        ("IndexBelow", bl(index=-1), "melee.blades[0].index"),
        ("TwiceIndex", mm(blades=[{"index": 0, "colliders": "Edge"}, {"index": 0, "colliders": "Handle"}]), "melee.blades[1].index"),
        ("BladeNode", bl(node="Nowhere"), "melee.blades[0].node"),
        ("LengthZero", bl(length=0), "melee.blades[0].length"),
        ("WidthText", bl(width="wide"), "melee.blades[0].width"),
        ("SharpBelow", bl(sharpness=-0.5), "melee.blades[0].sharpness"),
        ("NoBladeColliders", bl(colliders=_REMOVE), "melee.blades[0].colliders"),
        ("BladeCollidersEmpty", bl(colliders="Grip"), "melee.blades[0].colliders"),
    ]
    items, skipped = [melee_item("FineKnife")], {}
    for key, make, path in cases:
        items.append(make(key))
        skipped[key] = path
    v10("melee_mistakes", items, ok(["FineKnife"], skipped))


# ---------------------------------------------------------------------------------------------- format 2: template items
ROUND_TEMPLATE = "Round_9x19mm_FMJ_115gr"
MAGAZINE_TEMPLATE = "GPistol_9mm_17rd_Magazine"
GUN_TEMPLATE = "G17Gen3"
CALIBER_TEMPLATE = "RoundType_9x19mmParabellum"
FIT_TEMPLATE = "RC_Magazine_GPistol_9mm_FullSize"


def template_files():
    """the standard files, and made-up shapes for a round, a magazine, and a pistol (mesh 9 has two submeshes)"""
    files, _, mats = standard_files()
    cube, ce = box_mesh(0.1, 0.1, 0.1)
    rail, re_ = box_mesh(0.03, 0.03, 0.1, cy=0.015)
    shapes = [("Case", (0.0099, 0.0099, 0.019)), ("Bullet", (0.009, 0.009, 0.0155)), ("Frame", (0.03, 0.12, 0.18)),
              ("Slide", (0.026, 0.03, 0.186)), ("Barrel", (0.012, 0.012, 0.114)), ("MagBody", (0.022, 0.16, 0.034)),
              ("Follower", (0.02, 0.006, 0.03))]
    blobs = [(0, "Cube", cube, ce), (1, "RailBlock", rail, re_)]
    for n, (name, size) in enumerate(shapes):
        blob, e = box_mesh(*size)
        blobs.append((n + 2, name, blob, e))
    two, te = box_mesh(0.0099, 0.0099, 0.019)
    te = dict(te, sub=[[0, 18], [18, 18]])
    blobs.append((9, "TwoParts", two, te))
    bin_, entries = pack_meshes(blobs)
    files = dict(files, **{"meshes.bin": bin_})
    mats = mats + [{"id": "Brass", "color": [0.78, 0.6, 0.3], "roughness": 0.3, "metal": 1.0},
                   {"id": "Copper", "color": [0.72, 0.45, 0.3], "roughness": 0.35, "metal": 1.0},
                   {"id": "Polymer", "color": [0.08, 0.08, 0.09], "roughness": 0.7},
                   {"id": "Steel", "color": [0.3, 0.3, 0.32], "roughness": 0.4, "metal": 0.9}]
    return files, entries, mats


def doc2(items, materials, meshes, definitions=None, **top):
    d = doc(items, materials, meshes, version=2, minReader=2 if definitions else 1, **top)
    if definitions:
        d["definitions"] = definitions
        d["items"] = d.pop("items")
    return d


DEFINITIONS = [
    {"kind": "caliber", "id": "Test9", "name": "9x19 Test", "template": CALIBER_TEMPLATE, "contentId": "extref://tubekit.tests/Caliber/Test9"},
    {"kind": "magazineFit", "id": "TestFit", "name": "Test Pistol Magazine", "template": FIT_TEMPLATE},
]


def round_item(iid="TestHot9"):
    """every field of a round, velocityScale rather than velocity"""
    return {"id": iid, "kind": "round", "name": "9x19 Test +P", "mass": 0.0124,
            "nodes": [{"name": "Case", "mesh": 2, "materials": ["Brass"]},
                      {"name": "Bullet", "mesh": 3, "materials": ["Copper"], "pos": [0, 0, 0.0175], "rot": [0, 0, 0.38268343, 0.92387953],
                       "scale": [1, 1, 0.98]},
                      {"name": "Spent", "mesh": 2, "materials": ["Brass"]}],
            "round": {"template": ROUND_TEMPLATE, "caliber": "template", "liveNodes": ["Case", "Bullet"], "spentNodes": ["Spent"],
                      "projectiles": 1, "velocityScale": 1.1, "pressureScale": 1.15, "recoilScale": 1.1, "spread": 0.5, "inaccuracy": -0.5,
                      "projectile": {"mass": 0.0081, "diameter": 0.009, "length": 0.0155, "damageScale": 1.1, "dragScale": 1.0},
                      "inLoot": True},
            "sounds": {"impact": "click"},
            "vendo": {"name": "9x19 Test +P", "folders": ["item:" + ROUND_TEMPLATE], "description": "A made-up hot load for TubeKit's tests."}}


def magazine_item(iid="TestMag33"):
    """every field of a magazine"""
    return {"id": iid, "kind": "magazine", "name": "Test Pistol Magazine 33", "mass": 0.09,
            "nodes": [{"name": "Body", "mesh": 7, "materials": ["Polymer"], "pos": [0, -0.08, 0.01],
                       "colliders": [{"shape": "box", "center": [0, -0.08, 0.01], "size": [0.022, 0.16, 0.034]}]},
                      {"name": "Follower", "parent": "Body", "mesh": 8, "materials": ["Steel"], "pos": [0, 0.07, 0]}],
            "magazine": {"template": MAGAZINE_TEMPLATE, "fit": "template", "capacity": 33, "visibleRounds": 3, "hideTemplate": "body",
                         "follower": "Follower", "spring": False,
                         "stack": {"spacing": 0.0095, "straight": 0.05, "curveRadius": 0.4,
                                   "perRound": {"pos": [0, 0, 0.0005], "rot": [0.0087265, 0, 0, 0.9999619]}},
                         "colliders": "nodes", "inLoot": True, "calibers": ["template", CALIBER_TEMPLATE]},
            "vendo": {"name": "Test Pistol Magazine 33", "folders": ["item:" + MAGAZINE_TEMPLATE], "related": ["TestHot9"]}}


def firearm_item(iid="TestPistol"):
    """every field of a gun on a template"""
    return {"id": iid, "kind": "firearm_from_template", "name": "Test Pistol", "mass": 0.7,
            "contentId": "extref://tubekit.tests/Item/TestPistol",
            "nodes": [{"name": "Frame", "mesh": 4, "materials": ["Polymer"], "pos": [0, -0.04, 0], "castShadows": True,
                       "colliders": [{"shape": "box", "size": [0.03, 0.12, 0.18]}]},
                      {"name": "Slide", "mesh": 5, "materials": ["Steel"], "pos": [0, 0.035, 0.005],
                       "colliders": [{"shape": "box", "size": [0.026, 0.03, 0.186]}]},
                      {"name": "Barrel", "mesh": 6, "materials": ["Steel"], "pos": [0, 0.03, 0.01]},
                      {"name": "Muzzle", "pos": [0, 0.03, 0.098]},
                      {"name": "Chamber", "pos": [0, 0.03, -0.03]},
                      {"name": "Grip", "pos": [0, -0.05, -0.06], "rot": [0.17364818, 0, 0, 0.98480775]},
                      {"name": "UnderRail", "pos": [0, -0.01, 0.06]},
                      {"name": "Well", "pos": [0, -0.02, -0.025], "rot": [0.08715574, 0, 0, 0.9961947]}],
            "firearm": {"template": GUN_TEMPLATE,
                        "parts": [{"role": "frame", "node": "Frame"}, {"role": "slide", "node": "Slide"}, {"part": "G17Gen3_Barrel", "node": "Barrel", "pivot": True}],
                        "hideTemplate": "all", "colliders": "nodes",
                        "points": {"muzzle": "Muzzle", "action": "Chamber", "well": "Well", "mainGrip": "Grip", "rail:Rail_Under": "UnderRail"},
                        "slideTravel": 0.028, "recoilFactor": 1.1, "inaccuracyMOA": 2.5, "shotSoundFrom": GUN_TEMPLATE, "keepTags": True,
                        "calibers": ["template", "extref://footlong.base/RoundType/Test"], "fits": ["template", FIT_TEMPLATE]},
            "sounds": {"impact": "click"},
            "vendo": {"name": "Test Pistol", "folders": ["item:" + GUN_TEMPLATE], "description": "A made-up pistol for TubeKit's tests.",
                      "related": ["TestMag33", "TestHot9"]}}


def make_template_vectors():
    files, meshes, mats = template_files()

    def v2(name, items, expected, definitions=None, fs=None, **top):
        vector(name, doc2(items, mats, meshes, definitions, **top), expected, fs or files)

    # valid: every field, the least, and all five kinds with definitions
    v2("ok_round_full", [round_item()], ok(["TestHot9"]))
    v2("ok_round_minimal", [{"id": "Plain9", "kind": "round", "name": "Plain 9", "nodes": [{"name": "Case", "mesh": 2, "materials": ["Brass"]}],
                             "round": {"template": ROUND_TEMPLATE}}], ok(["Plain9"]))
    v2("ok_magazine_full", [magazine_item()], ok(["TestMag33"]))
    v2("ok_magazine_minimal", [{"id": "PlainMag", "kind": "magazine", "name": "Plain Magazine", "nodes": [{"name": "Body"}],
                                "magazine": {"template": MAGAZINE_TEMPLATE}}], ok(["PlainMag"]))
    v2("ok_firearm_full", [firearm_item()], ok(["TestPistol"]))
    v2("ok_firearm_minimal", [{"id": "PlainPistol", "kind": "firearm_from_template", "name": "Plain Pistol",
                               "nodes": [{"name": "Frame", "mesh": 4, "materials": ["Polymer"]}], "firearm": {"template": GUN_TEMPLATE}}],
       ok(["PlainPistol"]))
    # guns on the kinds of action that do not load themselves: each with its own roles. A pivot on a latch is taken, and
    # one on a cylinder (which the action point places) is ignored with a warning
    def manual(iid, template, roles, pivots=()):
        nodes = [{"name": r.capitalize() + "Part", "mesh": 4, "materials": ["Steel"], "pos": [0, 0.01 * k, 0.02 * k]} for k, r in enumerate(roles)]
        return {"id": iid, "kind": "firearm_from_template", "name": iid, "nodes": nodes + [{"name": "Muzzle", "pos": [0, 0.03, 0.6]}],
                "firearm": {"template": template, "hideTemplate": "bound",
                            "parts": [dict({"role": r, "node": r.capitalize() + "Part"}, **({"pivot": True} if r in pivots else {})) for r in roles],
                            "points": {"muzzle": "Muzzle"}}}
    v2("ok_firearm_actions", [manual("TestBoltGun", "M24A1", ["bolt", "boltHandle", "trigger", "safety"]),
                              manual("TestBreakGun", "ThrowbackSingleShotgun_12Gauge", ["barrel", "latch", "ejector", "hammer"], pivots=["latch"]),
                              manual("TestBlockGun", "RollingBlockRifle8x50", ["breechBlock", "ejector", "hammer"]),
                              manual("TestWheelGun", "PythonRevolver", ["cylinder", "crane", "latch", "ejector", "trigger"], pivots=["cylinder"])],
       ok(["TestBoltGun", "TestBreakGun", "TestBlockGun", "TestWheelGun"], warnings=1))
    # a pump that slides apart from the bolt and an action lock lever, by role (the SPAS-12's)
    v2("ok_firearm_lock_and_pump", [manual("TestSpasGun", "SPAS12", ["pump", "actionLock", "stock", "safety"])], ok(["TestSpasGun"]))
    rnd = round_item("OwnHot9")
    rnd["round"].update(caliber="own:Test9", velocity=380.5)
    del rnd["round"]["velocityScale"]
    rnd["round"]["projectile"] = None
    rnd["vendo"]["type"] = "misc"
    mag = magazine_item("OwnMag")
    mag["magazine"].update(fit="own:TestFit", hideTemplate=["Body_LOD0", "Body_LOD1"], follower=None, spring=True, colliders="template",
                           calibers=["own:Test9"])
    mag["magazine"]["stack"] = {"spacing": 0.009, "curveRadius": None, "perRound": {"pos": [0, 0.0001, 0]},
                                "top": {"pos": [0, 0.071, 0.002], "rot": [0.08715574, 0, 0, 0.9961947]}}
    gun = firearm_item("OwnPistol")
    gun["firearm"].update(hideTemplate="bound", colliders="template", points={"foreGrip": "Grip", "stock": None, "rail:Rail_Top": "UnderRail"},
                          calibers=["own:Test9", "template"], fits=["own:TestFit"])
    gun["firearm"]["parts"].append({"role": "trigger", "node": "Muzzle"})
    v2("ok_all_kinds", [cube_item(), rail_item(icon=False), rnd, mag, gun], ok(["TestCube", "TestRailBlock", "OwnHot9", "OwnMag", "OwnPistol"]),
       DEFINITIONS)

    # fields a template kind does not use: each ignored with a warning, the item still read
    wr = round_item("WarnRound")
    wr.update(grab={"points": []}, toggles=[{"name": "Lit"}], attachment={"kind": "other"}, drag=0.1)
    wr["nodes"][0]["showWhen"] = "Lit"
    wm = magazine_item("WarnMag")
    wm.update(grab={"distance": False}, recoilMass=0.2)
    wm["magazine"]["stack"]["top"] = {"pos": [0, 0.07, 0]}
    wg = firearm_item("WarnPistol")
    wg.update(attachment={"kind": "other"}, kinematic=True)
    wg["firearm"]["parts"].append({"role": "laser", "node": "Frame"})
    wg["firearm"]["points"]["scope"] = "UnderRail"
    wg["firearm"]["parts"][1]["pivot"] = True
    v2("ok_template_warnings", [wr, wm, wg], ok(["WarnRound", "WarnMag", "WarnPistol"], warnings=13))
    # definitions nothing of the package uses: a warning each, the package read
    v2("ok_unused_definitions", [cube_item()], ok(["TestCube"], warnings=3), DEFINITIONS)
    # a caliber used by a round but by no gun, a fit used by a gun but by no magazine
    rnd2 = round_item("HalfRound")
    rnd2["round"]["caliber"] = "own:Test9"
    gun2 = firearm_item("HalfPistol")
    gun2["firearm"]["fits"] = ["own:TestFit"]
    v2("ok_half_used_definitions", [rnd2, gun2], ok(["HalfRound", "HalfPistol"], warnings=2), DEFINITIONS)
    # a template kind in a version 1 package: skipped, the rest read
    v1 = doc([cube_item(), {"id": "Plain9", "kind": "round", "name": "Plain 9", "nodes": [{"name": "Case", "mesh": 2, "materials": ["Brass"]}],
                            "round": {"template": ROUND_TEMPLATE}}], mats, meshes)
    vector("template_kind_in_version_1", v1, ok(["TestCube"], {"Plain9": "kind"}), files)

    # definitions: a mistake fails the package
    base = doc2([round_item()], mats, meshes, DEFINITIONS)

    def defs_case(name, path, defs=None, **top):
        d = json.loads(json.dumps(base))
        if defs is not None:
            d["definitions"] = defs
        d.update(top)
        vector(name, d, err(path), files)

    def one(**change):
        d = dict(DEFINITIONS[0])
        for k, val in change.items():
            if val is _REMOVE:
                del d[k]
            else:
                d[k] = val
        return [d]
    defs_case("err_definitions_min_reader", "minReader", minReader=1)
    defs_case("err_definitions_not_list", "definitions", defs={"kind": "caliber"})
    defs_case("err_definition_not_object", "definitions[0]", defs=[5])
    defs_case("err_definition_no_kind", "definitions[0].kind", defs=one(kind=_REMOVE))
    defs_case("err_definition_kind", "definitions[0].kind", defs=one(kind="sightType"))
    defs_case("err_definition_no_id", "definitions[0].id", defs=one(id=_REMOVE))
    defs_case("err_definition_id", "definitions[0].id", defs=one(id="test 9"))
    defs_case("err_definition_dup_id", "definitions[1].id", defs=one() + [dict(DEFINITIONS[1], id="Test9")])
    defs_case("err_definition_no_name", "definitions[0].name", defs=one(name=_REMOVE))
    defs_case("err_definition_no_template", "definitions[0].template", defs=one(template=""))
    defs_case("err_definition_content_id", "definitions[0].contentId", defs=one(contentId="tubekit.tests/Caliber/Test9"))

    # item mistakes, one per rule, in one package per kind: each skipped with its path, the good one read
    def mistakes(name, make, fine, cases):
        items, skipped = [make(fine)], {}
        for key, change, path in cases:
            it = make(key)
            change(it)
            items.append(it)
            skipped[key] = path
        # the definitions are there for the own: cases, and the good item uses none of them: 3 warnings
        v2(name, items, ok([fine], skipped, warnings=3), DEFINITIONS)

    def obj(field, **c):
        def f(it):
            for k, val in c.items():
                if val is _REMOVE:
                    it[field].pop(k)
                else:
                    it[field][k] = val
        return f

    def sub(field, inner, **c):
        return lambda it: it[field][inner].update(c)

    def top(**c):
        def f(it):
            for k, val in c.items():
                if val is _REMOVE:
                    it.pop(k)
                else:
                    it[k] = val
        return f

    def node0(**c):
        return lambda it: it["nodes"][0].update(c)

    def add_node_and(change, node):
        def f(it):
            it["nodes"].append(node)
            change(it)
        return f

    r = lambda **c: obj("round", **c)
    mistakes("round_mistakes", round_item, "FineRound", [
        ("RoundMissing", top(round=_REMOVE), "round"),
        ("RoundNotObject", top(round=[1]), "round"),
        ("RoundNoTemplate", r(template=_REMOVE), "round.template"),
        ("RoundEmptyTemplate", r(template=""), "round.template"),
        ("BadCaliber", r(caliber="9mm"), "round.caliber"),
        ("OwnCaliberUnknown", r(caliber="own:Test10"), "round.caliber"),
        ("OwnCaliberIsFit", r(caliber="own:TestFit"), "round.caliber"),
        ("LiveNotList", r(liveNodes="Case"), "round.liveNodes"),
        ("LiveNotText", r(liveNodes=[1]), "round.liveNodes[0]"),
        ("LiveUnknown", r(liveNodes=["Case", "Primer"]), "round.liveNodes[1]"),
        ("LiveTwice", r(liveNodes=["Case", "Case"]), "round.liveNodes[1]"),
        ("LiveDrawsNothing", add_node_and(r(liveNodes=["Case", "Empty"]), {"name": "Empty"}), "round.liveNodes[1]"),
        ("SpentAlsoLive", r(spentNodes=["Bullet"]), "round.spentNodes[0]"),
        ("ProjectilesNegative", r(projectiles=-1), "round.projectiles"),
        ("ProjectilesFraction", r(projectiles=1.5), "round.projectiles"),
        ("VelocityZero", r(velocity=0, velocityScale=_REMOVE), "round.velocity"),
        ("VelocityAndScale", r(velocity=380), "round.velocityScale"),
        ("VelocityScaleZero", r(velocityScale=0), "round.velocityScale"),
        ("PressureZero", r(pressureScale=0), "round.pressureScale"),
        ("RecoilNegative", r(recoilScale=-1), "round.recoilScale"),
        ("SpreadNegative", r(spread=-0.5), "round.spread"),
        ("InaccuracyText", r(inaccuracy="1 MOA"), "round.inaccuracy"),
        ("ProjectileNotObject", r(projectile=5), "round.projectile"),
        ("ProjectileMassZero", sub("round", "projectile", mass=0), "round.projectile.mass"),
        ("ProjectileDiameter", sub("round", "projectile", diameter=-0.009), "round.projectile.diameter"),
        ("ProjectileLength", sub("round", "projectile", length=0), "round.projectile.length"),
        ("ProjectileDamage", sub("round", "projectile", damageScale=0), "round.projectile.damageScale"),
        ("ProjectileDrag", sub("round", "projectile", dragScale=-1), "round.projectile.dragScale"),
        ("RoundInLootText", r(inLoot="yes"), "round.inLoot"),
        ("NodeTwoSubmeshes", node0(mesh=9, materials=["Brass", "Copper"]), "nodes[0].mesh"),
    ])

    m = lambda **c: obj("magazine", **c)

    def own_fit_top(top):
        def f(it):
            it["magazine"]["fit"] = "own:TestFit"
            it["magazine"]["stack"]["top"] = top
        return f
    st = lambda **c: sub("magazine", "stack", **c)
    mistakes("magazine_mistakes", magazine_item, "FineMag", [
        ("MagMissing", top(magazine=_REMOVE), "magazine"),
        ("MagNotObject", top(magazine="GPistol"), "magazine"),
        ("MagNoTemplate", m(template=_REMOVE), "magazine.template"),
        ("MagEmptyTemplate", m(template=""), "magazine.template"),
        ("BadFit", m(fit="pistol"), "magazine.fit"),
        ("OwnFitUnknown", m(fit="own:OtherFit"), "magazine.fit"),
        ("OwnFitIsCaliber", m(fit="own:Test9"), "magazine.fit"),
        ("CapacityZero", m(capacity=0), "magazine.capacity"),
        ("CapacityFraction", m(capacity=33.5), "magazine.capacity"),
        ("VisibleOverCapacity", m(visibleRounds=34), "magazine.visibleRounds"),
        ("VisibleNegative", m(capacity=_REMOVE, visibleRounds=-1), "magazine.visibleRounds"),
        ("HideUnknownWord", m(hideTemplate="bound"), "magazine.hideTemplate"),
        ("HideNumber", m(hideTemplate=5), "magazine.hideTemplate"),
        ("HideEmptyName", m(hideTemplate=["", "Body"]), "magazine.hideTemplate[0]"),
        ("FollowerUnknown", m(follower="Spring"), "magazine.follower"),
        ("SpringText", m(spring="no"), "magazine.spring"),
        ("StackNotObject", m(stack=[0.01]), "magazine.stack"),
        ("SpacingZero", st(spacing=0), "magazine.stack.spacing"),
        ("StraightNegative", st(straight=-0.01), "magazine.stack.straight"),
        ("CurveZero", st(curveRadius=0), "magazine.stack.curveRadius"),
        ("PerRoundNotObject", st(perRound=[0, 0, 1]), "magazine.stack.perRound"),
        ("PerRoundPos", st(perRound={"pos": [0, 0]}), "magazine.stack.perRound.pos"),
        ("PerRoundRot", st(perRound={"rot": [0, 0, 0, 2]}), "magazine.stack.perRound.rot"),
        ("TopNotObject", own_fit_top([0, 0.07, 0]), "magazine.stack.top"),
        ("TopPos", own_fit_top({"pos": [0, 0.07]}), "magazine.stack.top.pos"),
        ("TopRot", own_fit_top({"rot": [0, 0, 0.5, 0.5]}), "magazine.stack.top.rot"),
        ("MagColliders", m(colliders="mesh"), "magazine.colliders"),
        ("MagInLootText", m(inLoot=1), "magazine.inLoot"),
        ("MagCalibersNotList", m(calibers="template"), "magazine.calibers"),
        ("MagCalibersEmpty", m(calibers=[]), "magazine.calibers"),
        ("MagCaliberNotText", m(calibers=[9]), "magazine.calibers[0]"),
        ("MagCaliberBadId", m(calibers=["template", "9x19 mm"]), "magazine.calibers[1]"),
        ("MagCaliberOwnUnknown", m(calibers=["own:Test10"]), "magazine.calibers[0]"),
        ("MagCaliberOwnIsFit", m(calibers=["own:TestFit"]), "magazine.calibers[0]"),
        ("MagCaliberOwnBadId", m(calibers=["own:Test 9"]), "magazine.calibers[0]"),
    ])

    g = lambda **c: obj("firearm", **c)

    def part(k, **c):
        return lambda it: it["firearm"]["parts"][k].update(c)

    def part_set(k, value):
        def f(it):
            it["firearm"]["parts"][k] = value
        return f
    mistakes("firearm_mistakes", firearm_item, "FinePistol", [
        ("GunMissing", top(firearm=_REMOVE), "firearm"),
        ("GunNotObject", top(firearm=True), "firearm"),
        ("GunNoTemplate", g(template=_REMOVE), "firearm.template"),
        ("GunEmptyTemplate", g(template=""), "firearm.template"),
        ("PartsNotList", g(parts={"frame": "Frame"}), "firearm.parts"),
        ("PartNotObject", part_set(0, "Frame"), "firearm.parts[0]"),
        ("PartAndRole", part(0, part="G17Gen3_Frame"), "firearm.parts[0]"),
        ("PartNorRole", part_set(0, {"node": "Frame"}), "firearm.parts[0]"),
        ("PartEmpty", part_set(2, {"part": "", "node": "Barrel"}), "firearm.parts[2].part"),
        ("PartNoNode", part_set(0, {"role": "frame"}), "firearm.parts[0].node"),
        ("PartUnknownNode", part(1, node="Hammer"), "firearm.parts[1].node"),
        ("PartNodeTwice", part(1, node="Frame"), "firearm.parts[1].node"),
        ("PivotText", part(0, pivot="yes"), "firearm.parts[0].pivot"),
        ("GunHideUnknownWord", g(hideTemplate="body"), "firearm.hideTemplate"),
        ("GunHideEmptyName", g(hideTemplate=[""]), "firearm.hideTemplate[0]"),
        ("GunColliders", g(colliders="none"), "firearm.colliders"),
        ("PointsNotObject", g(points=["Muzzle"]), "firearm.points"),
        ("PointUnknownNode", sub("firearm", "points", muzzle="Barrel_End"), "firearm.points.muzzle"),
        ("PointNotText", sub("firearm", "points", action=5), "firearm.points.action"),
        ("SlideTravelNegative", g(slideTravel=-0.01), "firearm.slideTravel"),
        ("RecoilFactorZero", g(recoilFactor=0), "firearm.recoilFactor"),
        ("InaccuracyNegative", g(inaccuracyMOA=-1), "firearm.inaccuracyMOA"),
        ("ShotSoundEmpty", g(shotSoundFrom=""), "firearm.shotSoundFrom"),
        ("KeepTagsText", g(keepTags="true"), "firearm.keepTags"),
        ("GunCalibersNotList", g(calibers={"a": 1}), "firearm.calibers"),
        ("GunCalibersEmpty", g(calibers=[]), "firearm.calibers"),
        ("GunCaliberOwnIsFit", g(calibers=["own:TestFit"]), "firearm.calibers[0]"),
        ("GunCaliberBadExtref", g(calibers=["extref://"]), "firearm.calibers[0]"),
        ("GunFitsEmpty", g(fits=[]), "firearm.fits"),
        ("GunFitNotText", g(fits=[None]), "firearm.fits[0]"),
        ("GunFitOwnUnknown", g(fits=["own:OtherFit"]), "firearm.fits[0]"),
        ("GunFitOwnIsCaliber", g(fits=["template", "own:Test9"]), "firearm.fits[1]"),
    ])


_REMOVE = object()


# ---------------------------------------------------------------------------------------------- format 3: hand shapes
# Every number is made up: a change is a turn of a few degrees, never a game shape.
def turn(axis, degrees):
    """a quaternion [x, y, z, w] of a turn about an axis, rounded to 7 places"""
    n = math.sqrt(sum(a * a for a in axis))
    h = math.radians(degrees) / 2
    return [round(a / n * math.sin(h), 7) for a in axis] + [round(math.cos(h), 7)]


def hand_shapes_prop():
    """the cube with a shaped grip: the main shape for both hands, and a trigger alternate of its own"""
    return [{"grabPoint": "Grip", "shape": "main",
             "right": {"joints": {"index2": turn([0, 0, 1], 12), "middle2": turn([0, 0, 1], -8)},
                       "wrist": {"move": [0, 0.004, -0.002], "turn": turn([1, 0, 0], 5)}},
             "left": {"base": "rest", "joints": {"thumb2": turn([0, 1, 0], 15)}}},
            {"grabPoint": "Grip", "shape": "TRIGGER_PRESS", "right": {"joints": {"index3": turn([0, 0, 1], 20)}}}]


def hand_shapes_gun():
    """a pistol's main grip by the template's object name: a changed main shape and one alternate of its own"""
    return [{"grabPoint": "_MainGrip",
             "right": {"joints": {"middle1": turn([0, 0, 1], 6), "ring2": turn([0, 0, 1], 10), "little2": turn([0, 0, 1], 10)},
                       "wrist": {"turn": turn([0, 1, 0], -4)}},
             "left": {"joints": {"ring2": turn([0, 0, 1], -10)}, "wrist": {"move": [0.002, 0, 0]}}},
            {"grabPoint": "_MainGrip", "shape": "TRIGGER_PRESS", "right": {"joints": {"index2": turn([0, 0, 1], 18)}}},
            {"grabPoint": "G17Gen3_Slide/_SlideGrab_RearPalm", "left": {"base": "game"}}]


HAND_CASES = [
    ("no change", [0.1, 0.2, 0.3, 0.927362], [0, 0, 0, 1], [0.01, -0.02, 0.09], [0, 0, 0], [0, 0, 0, 1]),
    ("a bend of 20 degrees", [0.1, 0.2, 0.3, 0.927362], turn([0, 0, 1], 20), [0.01, -0.02, 0.09], [0, 0.003, 0], turn([1, 0, 0], 10)),
    ("a twist on a turned base", turn([1, 1, 0], 70), turn([1, 0, 0], -35), [0, 0.05, -0.1], [0.004, -0.001, 0.002], turn([0, 1, 1], 25)),
    ("a large change", turn([0, 1, 0], 120), turn([1, 2, 3], 150), [-0.03, 0, 0.08], [-0.01, 0.01, 0.01], turn([3, 1, 0], -170)),
]


def make_hand_vectors():
    files, meshes, mats = template_files()

    def v3(name, items, expected, version=3):
        vector(name, doc(items, mats, meshes, version=version), expected, files)

    prop = cube_item("ShapedCube")
    prop["handShapes"] = hand_shapes_prop()
    gun = firearm_item("ShapedPistol")
    gun["handShapes"] = hand_shapes_gun()
    rnd = round_item("ShapedRound")
    rnd["handShapes"] = [{"grabPoint": "(root)", "right": {"base": "rest", "joints": {"index2": turn([0, 0, 1], 30)}}}]
    # a shape for a grab point the prop does not have: ignored with a warning, the item read
    odd = cube_item("OddCube")
    odd["handShapes"] = [{"grabPoint": "Handle", "right": {"joints": {"index2": turn([0, 0, 1], 5)}}}]
    v3("ok_hand_shapes", [prop, gun, rnd, odd], ok(["ShapedCube", "ShapedPistol", "ShapedRound", "OddCube"], warnings=1))
    # hand shapes in a package of version 2: ignored with a warning, the items read
    v3("hands_in_version_2", [prop, gun], ok(["ShapedCube", "ShapedPistol"], warnings=2), version=2)

    def shaped(iid, change):
        it = cube_item(iid)
        it["handShapes"] = json.loads(json.dumps(hand_shapes_prop()))
        change(it)
        return it

    def hs(k, **c):
        def f(it):
            for key, val in c.items():
                if val is _REMOVE:
                    it["handShapes"][k].pop(key)
                else:
                    it["handShapes"][k][key] = val
        return f

    def right(k, **c):
        def f(it):
            for key, val in c.items():
                it["handShapes"][k]["right"][key] = val
        return f

    def joint(k, name, val):
        return lambda it: it["handShapes"][k]["right"]["joints"].update({name: val})

    cases = [
        ("ShapesNotList", lambda it: it.update(handShapes={"grabPoint": "Grip"}), "handShapes"),
        ("ShapeNotObject", lambda it: it["handShapes"].append("Grip"), "handShapes[2]"),
        ("NoGrabPoint", hs(0, grabPoint=_REMOVE), "handShapes[0].grabPoint"),
        ("EmptyGrabPoint", hs(0, grabPoint=""), "handShapes[0].grabPoint"),
        ("BadShapeName", hs(1, shape="TRIGGER PRESS"), "handShapes[1].shape"),
        ("EmptyShapeName", hs(1, shape=""), "handShapes[1].shape"),
        ("SameShapeTwice", hs(1, shape="main"), "handShapes[1]"),
        ("NoHands", hs(1, right=_REMOVE), "handShapes[1]"),
        ("HandNotObject", hs(0, left=[1]), "handShapes[0].left"),
        ("BadBase", right(0, base="glove"), "handShapes[0].right.base"),
        ("JointsNotObject", right(0, joints=[1, 2]), "handShapes[0].right.joints"),
        ("UnknownJoint", joint(0, "IndexProximal", turn([0, 0, 1], 5)), "handShapes[0].right.joints.IndexProximal"),
        ("WristInJoints", joint(0, "wrist", [0, 0, 0, 1]), "handShapes[0].right.joints.wrist"),
        ("JointNotRotation", joint(0, "index4", [0, 0, 0, 2]), "handShapes[0].right.joints.index4"),
        ("JointThreeNumbers", joint(0, "index4", [0, 0, 1]), "handShapes[0].right.joints.index4"),
        ("WristNotObject", right(0, wrist=[0, 0, 0]), "handShapes[0].right.wrist"),
        ("WristMoveShort", right(0, wrist={"move": [0, 0]}), "handShapes[0].right.wrist.move"),
        ("WristTurnLong", right(0, wrist={"turn": [0, 0, 0, 1.5]}), "handShapes[0].right.wrist.turn"),
    ]
    items, skipped = [shaped("FineShapes", lambda it: None)], {}
    for key, change, path in cases:
        items.append(shaped(key, change))
        skipped[key] = path
    v3("hand_mistakes", items, ok(["FineShapes"], skipped))

    out = []
    for name, base_rot, change, base_pos, move, turn_ in HAND_CASES:
        out.append({"name": name, "baseRot": base_rot, "change": change, "basePos": base_pos, "move": move, "turn": turn_})
    write_json(VECTORS, "hands.json", {"cases": out})


# ---------------------------------------------------------------------------------------------- format 4: top steps and rails
def stepped_magazine(iid="SteppedMag"):
    """a magazine of 18 whose first four rounds below the top are drawn 2.5 mm apart"""
    it = magazine_item(iid)
    it["magazine"].update(fit="template", capacity=18, visibleRounds=18)
    it["magazine"]["stack"] = {"spacing": 0.0092, "curveRadius": None, "topSteps": [0.0025, 0.0025, 0.0025, 0.0025]}
    return it


def railed_pistol(iid="RailedPistol"):
    """a pistol with two rails of its own: one under the frame with every field, and one with the least, and its well's
    entry point 10 cm under the well, leaning back"""
    it = firearm_item(iid)
    it["nodes"].append({"name": "TopRail", "pos": [0, 0.05, 0.01]})
    it["nodes"].append({"name": "WellMouth", "pos": [0, -0.118, -0.047]})
    it["firearm"]["points"].pop("rail:Rail_Under")
    it["firearm"]["points"]["wellEntry"] = "WellMouth"
    it["firearm"]["rails"] = [{"name": "Rail_Own", "node": "UnderRail", "length": 0.04, "type": RAIL},
                              {"node": "TopRail", "length": 0}]
    return it


def make_fore_grip_vectors():
    """TubeKit 1.4.0: extra fore grips, foreGrip2 to foreGrip9, read with foreGrip and ignored with a warning without it.
    A name past 9 is an unknown point"""
    files, meshes, mats = template_files()
    two = firearm_item("TwoGripPistol")
    two["nodes"] += [{"name": "Grip2", "pos": [0, -0.03, 0.08]}, {"name": "Grip3", "pos": [0, -0.03, 0.12]}]
    two["firearm"]["points"].update({"foreGrip": "Grip2", "foreGrip2": "Grip2", "foreGrip3": "Grip3", "foreGrip10": "Grip3"})
    vector("ok_extra_fore_grips", doc([two], mats, meshes, version=10), ok(["TwoGripPistol"], warnings=1), files)
    lone = firearm_item("LoneGripPistol")
    lone["nodes"].append({"name": "Grip2", "pos": [0, -0.03, 0.08]})
    lone["firearm"]["points"].pop("foreGrip", None)
    lone["firearm"]["points"]["foreGrip2"] = "Grip2"
    vector("extra_fore_grip_alone", doc([lone], mats, meshes, version=10), ok(["LoneGripPistol"], warnings=1), files)
    bad = firearm_item("BadGripPistol")
    bad["firearm"]["points"].update({"foreGrip": bad["nodes"][0]["name"], "foreGrip2": "Nowhere"})
    vector("err_extra_fore_grip_node", doc([bad], mats, meshes, version=10), ok([], {"BadGripPistol": "firearm.points.foreGrip2"}), files)


def make_step_rail_vectors():
    files, meshes, mats = template_files()

    def v4(name, items, expected, version=4):
        vector(name, doc(items, mats, meshes, version=version), expected, files)

    v4("ok_steps_and_rails", [stepped_magazine(), railed_pistol()], ok(["SteppedMag", "RailedPistol"]))
    # each field of format 4 alone: a version 4 package reads it, version 3 ignores it with its warning
    entry_only = firearm_item("EntryOnlyPistol")
    entry_only["nodes"].append({"name": "WellMouth", "pos": [0, -0.118, -0.047]})
    entry_only["firearm"]["points"]["wellEntry"] = "WellMouth"
    rail_only = firearm_item("RailOnlyPistol")
    rail_only["firearm"]["rails"] = [{"node": "UnderRail", "length": 0.04}]
    rail_only["firearm"]["points"].pop("rail:Rail_Under")
    v4("ok_well_entry_only", [entry_only], ok(["EntryOnlyPistol"]))
    v4("well_entry_only_in_version_3", [entry_only], ok(["EntryOnlyPistol"], warnings=1), version=3)
    v4("ok_steps_only", [stepped_magazine("StepsOnlyMag")], ok(["StepsOnlyMag"]))
    v4("ok_rail_only", [rail_only], ok(["RailOnlyPistol"]))
    # in a package of version 3: each ignored with a warning, the items read
    v4("steps_and_rails_in_version_3", [stepped_magazine(), railed_pistol()], ok(["SteppedMag", "RailedPistol"], warnings=3), version=3)

    def mag(iid, change):
        it = stepped_magazine(iid)
        change(it["magazine"]["stack"])
        return it

    def gun(iid, change):
        it = railed_pistol(iid)
        change(it["firearm"])
        return it

    def rail(k, **c):
        def f(fa):
            for key, val in c.items():
                if val is _REMOVE:
                    fa["rails"][k].pop(key)
                else:
                    fa["rails"][k][key] = val
        return f
    cases = [
        (mag, "StepsNotList", lambda st: st.update(topSteps=0.0025), "magazine.stack.topSteps"),
        (mag, "StepsEmpty", lambda st: st.update(topSteps=[]), "magazine.stack.topSteps"),
        (mag, "StepZero", lambda st: st.update(topSteps=[0.0025, 0]), "magazine.stack.topSteps[1]"),
        (mag, "StepText", lambda st: st.update(topSteps=["2.5 mm"]), "magazine.stack.topSteps[0]"),
        (mag, "StepsPastCapacity", lambda st: st.update(topSteps=[0.0025] * 18), "magazine.stack.topSteps"),
        (gun, "RailsNotList", lambda fa: fa.update(rails={"node": "UnderRail"}), "firearm.rails"),
        (gun, "RailNotObject", lambda fa: fa["rails"].append("UnderRail"), "firearm.rails[2]"),
        (gun, "RailNoNode", rail(0, node=_REMOVE), "firearm.rails[0].node"),
        (gun, "RailUnknownNode", rail(0, node="Picatinny"), "firearm.rails[0].node"),
        (gun, "RailNodeTwice", rail(1, node="UnderRail"), "firearm.rails[1].node"),
        (gun, "RailEmptyName", rail(0, name=""), "firearm.rails[0].name"),
        (gun, "RailNameTwice", rail(1, name="Rail_Own"), "firearm.rails[1].name"),
        (gun, "RailNoLength", rail(0, length=_REMOVE), "firearm.rails[0].length"),
        (gun, "RailLengthNegative", rail(1, length=-0.01), "firearm.rails[1].length"),
        (gun, "RailBadType", rail(0, type="1913Rail"), "firearm.rails[0].type"),
        (gun, "EntryUnknownNode", lambda fa: fa["points"].update(wellEntry="Mouth"), "firearm.points.wellEntry"),
    ]
    items, skipped = [stepped_magazine("FineSteps"), railed_pistol("FineRails")], {}
    for make, key, change, path in cases:
        items.append(make(key, change))
        skipped[key] = path
    v4("step_rail_mistakes", items, ok(["FineSteps", "FineRails"], skipped))


# ---------------------------------------------------------------------------------------------- format 9: the top round and the lean
def raised_magazine(iid="RaisedMag", lean=6.0):
    """format 9: a magazine on the template's fit with a top round of its own and a leaned stack"""
    it = magazine_item(iid)
    it["magazine"]["stack"] = {"straight": 0, "curveRadius": None, "top": {"pos": [0, 0.073, -0.011], "rot": [-0.0348995, 0, 0, 0.9993908]},
                               "lean": lean}
    return it


def make_top_lean_vectors():
    files, meshes, mats = template_files()

    def v9(name, items, expected, version=9):
        vector(name, doc(items, mats, meshes, version=version), expected, files)

    v9("ok_top_and_lean", [raised_magazine()], ok(["RaisedMag"]))
    # below version 9: the top round on the template's fit and the lean, each ignored with its warning
    v9("top_and_lean_in_version_8", [raised_magazine()], ok(["RaisedMag"], warnings=2), version=8)
    lean_only = magazine_item("LeanOnlyMag")
    lean_only["magazine"]["stack"]["lean"] = -20
    v9("ok_lean_only", [lean_only], ok(["LeanOnlyMag"]))
    # a lean past TubeKit 1.2.0's 20 degrees, as TubeKit 1.2.1 reads it
    lean_wide = magazine_item("LeanWideMag")
    lean_wide["magazine"]["stack"]["lean"] = 30
    v9("ok_lean_wide", [lean_wide], ok(["LeanWideMag"]))
    items, skipped = [raised_magazine("FineRaised")], {}
    for key, lean in (("LeanText", "6 degrees"), ("LeanPastMost", 45.5), ("LeanPastLeast", -46), ("LeanList", [6])):
        items.append(raised_magazine(key, lean))
        skipped[key] = "magazine.stack.lean"
    v9("top_lean_mistakes", items, ok(["FineRaised"], skipped))


# ---------------------------------------------------------------------------------------------- format 5: the Hub
def hub_magazine(iid="HubMag"):
    """a magazine with every field of the hub block"""
    it = magazine_item(iid)
    it["magazine"]["inLoot"] = False
    it["hub"] = {"price": {"meat": 60, "mustard": 0, "metal": 70}, "unlockLevel": 6,
                 "chip": {"levels": ["FLevel_Bunker1_UpperReach", "extref://footlong.base/FLevel_Bunker2_Offices"], "chance": 0.3}}
    return it


def hub_round(iid="HubRound"):
    """a free round, listed from level 1"""
    it = round_item(iid)
    it["round"]["inLoot"] = False
    it["hub"] = {"price": {"meat": 0, "mustard": 0, "metal": 0}, "unlockLevel": 1}
    return it


def hub_pistol(iid="HubPistol"):
    """a gun at its template's price, on a chip in every campaign level, always"""
    it = firearm_item(iid)
    it.pop("contentId")
    it["hub"] = {"chip": {"levels": ["all"], "chance": 1}}
    return it


def make_hub_vectors():
    files, meshes, mats = template_files()

    def v5(name, items, expected, version=5):
        vector(name, doc(items, mats, meshes, version=version), expected, files)

    v5("ok_hub", [hub_magazine(), hub_round(), hub_pistol()], ok(["HubMag", "HubRound", "HubPistol"]))
    # one field alone, the rest the defaults: the template's price, no chip
    alone = magazine_item("HubUnlockOnly")
    alone["hub"] = {"unlockLevel": 30}
    part = round_item("HubMeatOnly")
    part["hub"] = {"price": {"meat": 5}, "unlockLevel": 2}
    v5("ok_hub_fields_alone", [alone, part], ok(["HubUnlockOnly", "HubMeatOnly"]))
    # in a package of version 4: each block ignored with a warning, the items read
    v5("hub_in_version_4", [hub_magazine(), hub_round(), hub_pistol()], ok(["HubMag", "HubRound", "HubPistol"], warnings=3), version=4)
    # kept with a warning: a price a Facility VendO cannot hold, and no way to buy it
    dear = magazine_item("HubDear")
    dear["hub"] = {"price": {"meat": 5001, "mustard": 30000, "metal": 1}, "unlockLevel": 3}
    never = magazine_item("HubNever")
    never["hub"] = {"price": {"meat": 1}}
    # left out with a warning: a prop and an attachment with no price (they have no template), and an item with no
    # vendo part
    prop = cube_item("HubCube")
    prop["hub"] = {"unlockLevel": 2}
    rail = rail_item("HubRailBlock", icon=False)
    rail["hub"] = {"unlockLevel": 2}
    hidden = magazine_item("HubNoVendo")
    hidden.pop("vendo")
    hidden["hub"] = {"unlockLevel": 2}
    v5("hub_warnings", [dear, never, prop, rail, hidden], ok(["HubDear", "HubNever", "HubCube", "HubRailBlock", "HubNoVendo"], warnings=6))
    # props and attachments are sold with a price of their own: every field, and one resource alone (the others 0)
    cube = cube_item("HubCubeSold")
    cube["hub"] = {"price": {"meat": 90, "mustard": 150, "metal": 60}, "unlockLevel": 5,
                   "chip": {"levels": ["FLevel_Bunker2_Offices"], "chance": 0.5}}
    block = rail_item("HubRailSold", icon=False)
    block["hub"] = {"price": {"mustard": 20}, "chip": {"levels": ["all"]}}
    free = cube_item("HubCubeFree")
    free["hub"] = {"price": {"meat": 0}, "unlockLevel": 1}
    v5("ok_hub_built", [cube, block, free], ok(["HubCubeSold", "HubRailSold", "HubCubeFree"]))
    # a prop or an attachment with no resource in its price: the hub block left out with a warning, the item read
    def priceless(make, iid, hub):
        it = make(iid)
        it["hub"] = hub
        return it
    built = [
        priceless(cube_item, "HubCubeNoPrice", {"unlockLevel": 2}),
        priceless(cube_item, "HubCubeEmptyPrice", {"price": {}, "unlockLevel": 2}),
        priceless(cube_item, "HubCubeNullPrice", {"price": None, "unlockLevel": 2}),
        priceless(cube_item, "HubCubeNullMeat", {"price": {"meat": None}, "chip": {"levels": ["all"]}}),
        priceless(lambda i: rail_item(i, icon=False), "HubRailNoPrice", {"chip": {"levels": ["all"]}}),
    ]
    v5("hub_built_mistakes", built, ok([i["id"] for i in built], warnings=len(built)))

    # each mistake leaves the hub block out with a warning, and the item is read
    def bad(iid, hub):
        it = magazine_item(iid)
        it["hub"] = hub
        return it
    cases = [
        ("HubNotObject", ["unlockLevel", 2]),
        ("HubPriceNotObject", {"price": 60, "unlockLevel": 2}),
        ("HubMeatNegative", {"price": {"meat": -1}, "unlockLevel": 2}),
        ("HubMustardFraction", {"price": {"mustard": 1.5}, "unlockLevel": 2}),
        ("HubMetalText", {"price": {"metal": "70"}, "unlockLevel": 2}),
        ("HubMetalTooMuch", {"price": {"metal": 30001}, "unlockLevel": 2}),
        ("HubUnlockZero", {"unlockLevel": 0}),
        ("HubUnlockPastThirty", {"unlockLevel": 31}),
        ("HubUnlockFraction", {"unlockLevel": 2.5}),
        ("HubChipNotObject", {"chip": ["all"]}),
        ("HubLevelsNotList", {"chip": {"levels": "all"}}),
        ("HubLevelSpace", {"chip": {"levels": ["Upper Reach"]}}),
        ("HubLevelNumber", {"chip": {"levels": [1]}}),
        ("HubChanceZero", {"chip": {"levels": ["all"], "chance": 0}}),
        ("HubChanceAboveOne", {"chip": {"levels": ["all"], "chance": 1.01}}),
        ("HubChanceText", {"chip": {"levels": ["all"], "chance": "0.5"}}),
    ]
    items = [hub_magazine("FineHub")] + [bad(k, h) for k, h in cases]
    v5("hub_mistakes", items, ok([i["id"] for i in items], warnings=len(cases)))


# ---------------------------------------------------------------------------------------------- format 6: working parts and mount types
MOUNT_TYPES = [{"kind": "mountType", "id": "TestDovetail", "name": "Test Dovetail", "template": "1913Rail"}]
DOVETAIL = "own:TestDovetail"
RETICLE = "tex/reticle.f45t"


def part_files():
    """the template files and a made-up reticle: a small red square"""
    files, meshes, mats = template_files()
    return dict(files, **{RETICLE: texture([255, 0, 0, 255], size=8)}), meshes, mats


def laser_item(iid="TestLaserBlock", mounts=None):
    """the rail block with a laser that shines from its front, on its own mount type"""
    it = rail_item(iid, icon=False)
    it["attachment"]["mounts"] = mounts or [DOVETAIL]
    it["nodes"].append({"name": "Emitter", "parent": "Body", "pos": [0, 0.015, 0.05],
                        "laser": {"copyFrom": "Laser_Nstar", "color": [2, 0, 0], "range": 80, "on": True}})
    return it


def reflex_item(iid="TestReflexSight"):
    """the rail block with a holographic sight: a quad lens, a reticle of its own, two colors, and three brightness steps"""
    it = rail_item(iid, icon=False)
    it["attachment"]["kind"] = "optic"
    it["nodes"].append({"name": "Lens", "parent": "Body", "primitive": "quad", "materials": ["Glow"], "pos": [0, 0.04, 0], "scale": [0.03, 0.03, 1],
                        "reflex": {"copyFrom": "Reflex_MicroT2", "holographic": True, "distance": 50, "reticle": RETICLE, "reticleSize": 1.5,
                                   "colors": [[1, 0, 0], [0, 1, 0, 0.5]], "brightness": [0.5, 1, 2]}})
    return it


def scope_item(iid="TestScope"):
    """the rail block with a scope: an eyepiece and an objective lens, a ring to twist, zoom from 1 to 6"""
    it = rail_item(iid, icon=False)
    it["attachment"]["kind"] = "optic"
    it["nodes"].append({"name": "Eyepiece", "parent": "Body", "primitive": "quad", "materials": ["Glow"], "pos": [0, 0.04, -0.05], "scale": [0.03, 0.03, 1],
                        "scope": {"copyFrom": "Scope_VRZ_1_6x24mm", "objective": "Objective", "ring": "Ring", "zoom": [1, 6], "fieldOfView": 20,
                                  "ringTurn": -90, "reticle": RETICLE, "reticleSize": 0.8}})
    it["nodes"].append({"name": "Objective", "parent": "Body", "primitive": "quad", "materials": ["Glow"], "pos": [0, 0.04, 0.05], "scale": [0.03, 0.03, 1]})
    it["nodes"].append({"name": "Ring", "parent": "Body", "pos": [0, 0.04, -0.04]})
    return it


def mount_prop(iid="TestMountCube", top=DOVETAIL):
    """the cube with two mounts: one of the package's own type on top, and a Picatinny rail on its side"""
    it = cube_item(iid)
    it["nodes"].append({"name": "TopMount", "parent": "Body", "pos": [0, 0.05, 0], "mount": {"type": top, "length": 0.08}})
    it["nodes"].append({"name": "SideMount", "parent": "Body", "pos": [0.05, 0, 0], "rot": [0, 0, -0.70710678, 0.70710678], "mount": {"length": 0.05}})
    return it


def dovetail_pistol(iid="DovetailPistol"):
    """the railed pistol whose top rail is the package's own mount type"""
    it = railed_pistol(iid)
    it["firearm"]["rails"][1]["type"] = DOVETAIL
    return it


def make_part_vectors():
    files, meshes, mats = part_files()

    def v6(name, items, expected, version=6, definitions=None):
        d = doc(items, mats, meshes, version=version, minReader=6 if definitions else 1)
        if definitions:
            d["definitions"] = definitions
            d["items"] = d.pop("items")
        vector(name, d, expected, files)

    # every field of format 6, with a mount type of the package's own on an attachment, an item's mount, and a gun's rail
    v6("ok_parts", [laser_item(), reflex_item(), scope_item(), mount_prop(), dovetail_pistol()],
       ok(["TestLaserBlock", "TestReflexSight", "TestScope", "TestMountCube", "DovetailPistol"]), definitions=MOUNT_TYPES)
    # the least of each: the defaults
    least = rail_item("LeastParts", icon=False)
    least["nodes"].append({"name": "Emitter", "parent": "Body", "laser": {}})
    least_sight = rail_item("LeastSight", icon=False)
    least_sight["nodes"].append({"name": "Lens", "parent": "Body", "primitive": "quad", "materials": ["Glow"], "reflex": {}})
    least_scope = rail_item("LeastScope", icon=False)
    least_scope["nodes"].append({"name": "Eyepiece", "parent": "Body", "mesh": 1, "materials": ["Dark"], "scope": {}})
    least_mount = cube_item("LeastMount")
    least_mount["nodes"].append({"name": "Mount", "mount": {"length": 0}})
    v6("ok_parts_least", [least, least_sight, least_scope, least_mount], ok(["LeastParts", "LeastSight", "LeastScope", "LeastMount"]))

    # each ignored with a warning, the item read: a laser on an item no hand can take and on one with no grab point, a
    # ring on an item no hand can take, parts on template kinds, and a mount type nothing uses
    no_grab = laser_item("LaserNoGrab", mounts=[RAIL])
    no_grab["grab"] = None
    no_points = cube_item("LaserNoPoints")
    no_points.pop("grab")
    no_points["nodes"].append({"name": "Emitter", "laser": {}})
    ring_no_grab = scope_item("RingNoGrab")
    ring_no_grab["grab"] = None
    rnd = round_item("LaserRound")
    rnd["nodes"][0]["laser"] = {}
    gun = firearm_item("ScopePistol")
    gun["nodes"][6]["scope"] = {"zoom": [2, 2]}
    gun["nodes"][7]["mount"] = {"length": 0.02}
    v6("parts_warnings", [no_grab, no_points, ring_no_grab, rnd, gun],
       ok(["LaserNoGrab", "LaserNoPoints", "RingNoGrab", "LaserRound", "ScopePistol"], warnings=7),
       definitions=[{"kind": "mountType", "id": "Unused", "name": "Unused", "template": "extref://footlong.base/1913Rail"}])
    # in a package of version 5: each node's part ignored with a warning, the items read
    v6("parts_in_version_5", [laser_item("OldLaser", mounts=[RAIL]), reflex_item("OldSight"), scope_item("OldScope"), mount_prop("OldMounts", top=RAIL)],
       ok(["OldLaser", "OldSight", "OldScope", "OldMounts"], warnings=5), version=5)
    # own:<id> in a package of version 5 needs no definition: kept as before, and it fits nothing (the node's mount is
    # ignored as every part is)
    old_own = rail_item("OldOwnMount", icon=False)
    old_own["attachment"]["mounts"] = ["own:Nothing"]
    old_rail = railed_pistol("OldOwnRail")
    old_rail["firearm"]["rails"][1]["type"] = "own:Nothing"
    v6("own_mount_in_version_5", [old_own, old_rail, mount_prop("OldOwnNode", top="own:Nothing")],
       ok(["OldOwnMount", "OldOwnRail", "OldOwnNode"], warnings=2), version=5)
    # a mount type needs minReader 6: the package fails
    d = doc([laser_item()], mats, meshes, version=6, minReader=5)
    d["definitions"] = MOUNT_TYPES
    d["items"] = d.pop("items")
    vector("err_mount_type_min_reader", d, err("minReader"), files)

    # item mistakes, one per rule, in one package: each skipped with its path, the good one read
    def with_node(make, k, key, val):
        def f(iid):
            it = make(iid)
            it["nodes"][k][key] = val
            return it
        return f

    def change(make, k, key, **c):
        def f(iid):
            it = make(iid)
            for name, val in c.items():
                if val is _REMOVE:
                    it["nodes"][k][key].pop(name)
                else:
                    it["nodes"][k][key][name] = val
            return it
        return f
    lz = lambda **c: change(laser_item, 4, "laser", **c)
    rx = lambda **c: change(reflex_item, 4, "reflex", **c)
    sc = lambda **c: change(scope_item, 4, "scope", **c)
    mt = lambda **c: change(mount_prop, 1, "mount", **c)

    def no_lens(iid):
        it = reflex_item(iid)
        it["nodes"][4].pop("primitive")
        it["nodes"][4].pop("materials")
        return it

    def two_parts(iid):
        it = laser_item(iid)
        it["nodes"][4]["mount"] = {"length": 0.01}
        return it

    def att_mount(iid):
        return laser_item(iid, mounts=[RAIL, "own:Nope"])

    def rail_own(iid):
        it = dovetail_pistol(iid)
        it["firearm"]["rails"][0]["type"] = "own:Nope"
        return it
    cases = [
        ("LaserNotObject", with_node(laser_item, 4, "laser", 5), "nodes[4].laser"),
        ("LaserCopyFromEmpty", lz(copyFrom=""), "nodes[4].laser.copyFrom"),
        ("LaserCopyFromSpace", lz(copyFrom="Laser Nstar"), "nodes[4].laser.copyFrom"),
        ("LaserCopyFromNumber", lz(copyFrom=5), "nodes[4].laser.copyFrom"),
        ("LaserColorShort", lz(color=[1, 0]), "nodes[4].laser.color"),
        ("LaserColorNegative", lz(color=[1, -1, 0]), "nodes[4].laser.color"),
        ("LaserAlphaOverOne", lz(color=[1, 0, 0, 2]), "nodes[4].laser.color"),
        ("LaserRangeZero", lz(range=0), "nodes[4].laser.range"),
        ("LaserOnText", lz(on="yes"), "nodes[4].laser.on"),
        ("ReflexNotObject", with_node(reflex_item, 4, "reflex", [1]), "nodes[4].reflex"),
        ("ReflexHoloText", rx(holographic="yes"), "nodes[4].reflex.holographic"),
        ("ReflexDistanceZero", rx(distance=0), "nodes[4].reflex.distance"),
        ("ReflexReticlePng", rx(reticle="tex/reticle.png"), "nodes[4].reflex.reticle"),
        ("ReflexReticleOutside", rx(reticle="../reticle.f45t"), "nodes[4].reflex.reticle"),
        ("ReflexReticleMissing", rx(reticle="tex/none.f45t"), "nodes[4].reflex.reticle"),
        ("ReflexReticleSizeZero", rx(reticleSize=0), "nodes[4].reflex.reticleSize"),
        ("ReflexColorsNotList", rx(colors="red"), "nodes[4].reflex.colors"),
        ("ReflexColorsEmpty", rx(colors=[]), "nodes[4].reflex.colors"),
        ("ReflexColorOverOne", rx(colors=[[1, 0, 0], [2, 0, 0]]), "nodes[4].reflex.colors[1]"),
        ("ReflexBrightnessNotList", rx(brightness=1), "nodes[4].reflex.brightness"),
        ("ReflexBrightnessEmpty", rx(brightness=[]), "nodes[4].reflex.brightness"),
        ("ReflexBrightnessZero", rx(brightness=[1, 0]), "nodes[4].reflex.brightness[1]"),
        ("ScopeNotObject", with_node(scope_item, 4, "scope", "x"), "nodes[4].scope"),
        ("ScopeObjectiveNumber", sc(objective=5), "nodes[4].scope.objective"),
        ("ScopeZoomOne", sc(zoom=[2]), "nodes[4].scope.zoom"),
        ("ScopeZoomZero", sc(zoom=[0, 4]), "nodes[4].scope.zoom"),
        ("ScopeZoomBackwards", sc(zoom=[4, 2]), "nodes[4].scope.zoom"),
        ("ScopeFovZero", sc(fieldOfView=0), "nodes[4].scope.fieldOfView"),
        ("ScopeFovNinety", sc(fieldOfView=90), "nodes[4].scope.fieldOfView"),
        ("ScopeRingTurnZero", sc(ringTurn=0), "nodes[4].scope.ringTurn"),
        ("ScopeReticleMissing", sc(reticle="tex/none.f45t"), "nodes[4].scope.reticle"),
        ("ScopeReticleSizeNegative", sc(reticleSize=-1), "nodes[4].scope.reticleSize"),
        ("MountNotObject", with_node(mount_prop, 1, "mount", 0.08), "nodes[1].mount"),
        ("MountNoLength", mt(length=_REMOVE), "nodes[1].mount.length"),
        ("MountLengthNegative", mt(length=-0.01), "nodes[1].mount.length"),
        ("MountShortType", mt(type="1913Rail"), "nodes[1].mount.type"),
        ("MountOwnBadId", mt(type="own:Test Dovetail"), "nodes[1].mount.type"),
        ("TwoPartsOnANode", two_parts, "nodes[4]"),
        ("TwoSights", with_node(scope_item, 5, "reflex", {}), "nodes[5].reflex"),
        ("LensDrawsNothing", no_lens, "nodes[4].reflex"),
        ("ObjectiveIsEyepiece", sc(objective="Eyepiece"), "nodes[4].scope.objective"),
        ("ObjectiveUnknown", sc(objective="FrontLens"), "nodes[4].scope.objective"),
        ("ObjectiveDrawsNothing", sc(objective="Ring"), "nodes[4].scope.objective"),
        ("RingIsEyepiece", sc(ring="Eyepiece"), "nodes[4].scope.ring"),
        ("RingUnknown", sc(ring="Knob"), "nodes[4].scope.ring"),
        ("OwnMountUnknown", att_mount, "attachment.mounts[1]"),
        ("OwnNodeMountUnknown", mt(type="own:Nope"), "nodes[1].mount.type"),
        ("OwnRailUnknown", rail_own, "firearm.rails[0].type"),
    ]
    items, skipped = [laser_item("FineParts")], {}
    for key, make, path in cases:
        items.append(make(key))
        skipped[key] = path
    v6("part_mistakes", items, ok(["FineParts"], skipped), definitions=MOUNT_TYPES)


# ---------------------------------------------------------------------------------------------- format 7: gloves
GLOVE_TEMPLATE = "Gloves_Tactical_1"
GLOVE_BASE, GLOVE_NORMAL, GLOVE_PACKED = "tex/glove.f45t", "tex/glove_n.f45t", "tex/glove_orm.f45t"


def glove_files():
    """the template files, and three made-up maps of a glove: a color map and two linear ones"""
    files, meshes, mats = template_files()
    return dict(files, **{GLOVE_BASE: texture([200, 40, 40, 255], size=8), GLOVE_NORMAL: texture([128, 128, 128, 128], linear=True, size=8),
                          GLOVE_PACKED: texture([255, 120, 0, 255], linear=True, size=8)}), meshes, mats


def glove_item(iid="TestGlove"):
    """every field of a glove: its own maps, a tint, the normal map's strength, a pickup of its own, the VendO, and the Hub"""
    return {"id": iid, "kind": "gloves", "name": "Test Grid Gloves", "mass": 0.2,
            "nodes": [{"name": "Pickup", "mesh": 0, "materials": ["Gray"], "scale": [0.6, 0.3, 0.9],
                       "colliders": [{"shape": "box", "size": [0.06, 0.03, 0.09]}]}],
            "gloves": {"template": GLOVE_TEMPLATE,
                       "material": {"base": GLOVE_BASE, "normal": GLOVE_NORMAL, "packed": GLOVE_PACKED, "color": [1, 0.9, 0.9], "normalScale": 0.8}},
            "vendo": {"name": "Test Grid Gloves", "description": "Made-up gloves for TubeKit's tests."},
            "hub": {"price": {"meat": 20}, "unlockLevel": 2}}


def make_glove_vectors():
    files, meshes, mats = glove_files()

    def v7(name, items, expected, version=7):
        vector(name, doc(items, mats, meshes, version=version), expected, files)

    least = {"id": "PlainGlove", "kind": "gloves", "name": "Plain Gloves", "gloves": {"template": GLOVE_TEMPLATE, "material": {"base": GLOVE_BASE}}}
    no_nodes = {"id": "EmptyNodes", "kind": "gloves", "name": "Empty Nodes", "nodes": [],
                "gloves": {"template": "Tactical Gloves", "material": {"base": GLOVE_BASE, "color": [0.5, 0.5, 0.5, 1]}}}
    v7("ok_gloves", [glove_item(), least, no_nodes], ok(["TestGlove", "PlainGlove", "EmptyNodes"]))
    # in a package of version 6: skipped, the other kinds read
    v7("gloves_in_version_6", [least, cube_item()], ok(["TestCube"], {"PlainGlove": "kind"}), version=6)
    # each ignored with a warning, the item read: fields of format 1 a glove does not use, and material values it keeps
    # its template's for
    loud = glove_item("LoudGlove")
    loud.update({"drag": 0.1, "grab": None, "toggles": [{"name": "T"}]})
    loud["nodes"][0]["showWhen"] = "T"
    loud["gloves"]["material"].update({"roughness": 0.2, "tiling": [2, 2], "emissionMap": GLOVE_BASE, "blend": "opaque"})
    v7("glove_warnings", [loud], ok(["LoudGlove"], warnings=7))

    def g(**c):
        def f(iid):
            it = glove_item(iid)
            for k, val in c.items():
                if val is _REMOVE:
                    it["gloves"].pop(k)
                else:
                    it["gloves"][k] = val
            return it
        return f

    def m(**c):
        def f(iid):
            it = glove_item(iid)
            for k, val in c.items():
                if val is _REMOVE:
                    it["gloves"]["material"].pop(k)
                else:
                    it["gloves"]["material"][k] = val
            return it
        return f

    def top(**c):
        def f(iid):
            it = glove_item(iid)
            for k, val in c.items():
                if val is _REMOVE:
                    it.pop(k)
                else:
                    it[k] = val
            return it
        return f
    cases = [
        ("NoGloves", top(gloves=_REMOVE), "gloves"),
        ("GlovesNotObject", top(gloves="Gloves_Tactical_1"), "gloves"),
        ("NoTemplate", g(template=_REMOVE), "gloves.template"),
        ("TemplateEmpty", g(template=""), "gloves.template"),
        ("TemplateNumber", g(template=7), "gloves.template"),
        ("NoMaterial", g(material=_REMOVE), "gloves.material"),
        ("MaterialNotObject", g(material="Gray"), "gloves.material"),
        ("NoBase", m(base=_REMOVE), "gloves.material.base"),
        ("BasePng", m(base="tex/glove.png"), "gloves.material.base"),
        ("BaseOutside", m(base="../glove.f45t"), "gloves.material.base"),
        ("BaseMissing", m(base="tex/none.f45t"), "gloves.material.base"),
        ("NormalMissing", m(normal="tex/none_n.f45t"), "gloves.material.normal"),
        ("PackedNotText", m(packed=5), "gloves.material.packed"),
        ("ColorShort", m(color=[1, 1]), "gloves.material.color"),
        ("ColorOverOne", m(color=[1, 2, 1]), "gloves.material.color"),
        ("NormalScaleText", m(normalScale="strong"), "gloves.material.normalScale"),
        ("NodesNotList", top(nodes={"name": "Pickup"}), "nodes"),
        ("NoName", top(name=_REMOVE), "name"),
    ]
    items, skipped = [glove_item("FineGlove")], {}
    for key, make, path in cases:
        items.append(make(key))
        skipped[key] = path
    v7("glove_mistakes", items, ok(["FineGlove"], skipped))


# ---------------------------------------------------------------------------------------------- format 8: skins
SKIN_OVERLAY, SKIN_BASE, SKIN_NORMAL, SKIN_PACKED = "tex/skin_paint.f45t", "tex/skin_base.f45t", "tex/skin_n.f45t", "tex/skin_orm.f45t"


def skin_files():
    """the standard files, and four made-up maps of a skin: a paint layer with clear parts, a whole base map, and two linear ones"""
    files, meshes, mats = standard_files()
    return dict(files, **{SKIN_OVERLAY: texture([200, 40, 40, 128], size=8), SKIN_BASE: texture([40, 160, 60, 255], size=8),
                          SKIN_NORMAL: texture([128, 128, 128, 128], linear=True, size=8),
                          SKIN_PACKED: texture([255, 120, 0, 255], linear=True, size=8)}), meshes, mats


def skin(sid="PaintedPistol"):
    """every field of a skin: two items, an overlay with a normal map, a tint and its strength, a replaced base map with a
    packed map, and a tint alone"""
    return {"id": sid, "name": "Painted Pistol", "items": ["G17Gen3", "extref://footlong.base/G22Gen3"],
            "materials": [
                {"material": "G17Gen3", "base": SKIN_OVERLAY, "normal": SKIN_NORMAL, "color": [1, 0.95, 0.9], "normalScale": 0.8},
                {"material": "G17Gen3_Mag", "mode": "replace", "base": SKIN_BASE, "packed": SKIN_PACKED},
                {"material": "FootlongStandard_Metal_Black", "color": [0.2, 0.2, 0.25, 1]}]}


def make_skin_vectors():
    files, meshes, mats = skin_files()

    def v8(name, items, skins, expected, version=8, **top):
        d = doc(items, mats, meshes, version=version, **top)
        d["skins"] = skins
        vector(name, d, expected, files)

    least = {"id": "Tint", "name": "Tint", "items": ["M4A1"], "materials": [{"material": "M4A1Lower", "color": [0.5, 0.4, 0.3]}]}
    replaced = {"id": "Desert", "name": "Desert", "items": ["M4A1"],
                "materials": [{"material": "M4A1Upper", "mode": "replace", "base": SKIN_BASE, "normal": SKIN_NORMAL, "packed": SKIN_PACKED}]}
    # a package of skins alone, with the empty items list every writer writes
    v8("ok_skins", [], [skin(), least, replaced], dict(ok([]), skins=["PaintedPistol", "Tint", "Desert"]))
    v8("ok_skins_and_items", [cube_item()], [least], dict(ok(["TestCube"]), skins=["Tint"]))
    # below version 8: ignored with one warning, the items read
    v8("skins_in_version_7", [cube_item()], [least], ok(["TestCube"], warnings=1), version=7)
    # a packed map in overlay mode: ignored with a warning, the skin read
    loud = skin("LoudSkin")
    loud["materials"][0]["packed"] = SKIN_PACKED
    v8("skin_warnings", [], [loud], dict(ok([], warnings=1), skins=["LoudSkin"]))
    # skins not a list: a mistake of the top level
    v8("skins_not_list", [cube_item()], {"id": "Tint"}, err("skins"))

    def top(**c):
        def f(sid):
            s = skin(sid)
            for k, val in c.items():
                if val is _REMOVE:
                    s.pop(k)
                else:
                    s[k] = val
            return s
        return f

    def m(**c):
        def f(sid):
            s = skin(sid)
            for k, val in c.items():
                if val is _REMOVE:
                    s["materials"][0].pop(k)
                else:
                    s["materials"][0][k] = val
            return s
        return f
    cases = [
        ("NoName", top(name=_REMOVE), "name"),
        ("NoItems", top(items=_REMOVE), "items"),
        ("ItemsEmpty", top(items=[]), "items"),
        ("ItemsNotList", top(items="G17Gen3"), "items"),
        ("ItemEmpty", top(items=[""]), "items[0]"),
        ("ItemWithSpace", top(items=["G17 Gen3"]), "items[0]"),
        ("ItemNumber", top(items=["G17Gen3", 5]), "items[1]"),
        ("ItemTwice", top(items=["G17Gen3", "G17Gen3"]), "items[1]"),
        ("NoMaterials", top(materials=_REMOVE), "materials"),
        ("MaterialsEmpty", top(materials=[]), "materials"),
        ("EntryNotObject", top(materials=["G17Gen3"]), "materials[0]"),
        ("NoMaterialName", m(material=_REMOVE), "materials[0].material"),
        ("MaterialTwice", top(materials=[{"material": "A", "color": [1, 1, 1]}, {"material": "A", "color": [1, 0, 0]}]), "materials[1].material"),
        ("NothingGiven", top(materials=[{"material": "A", "mode": "replace"}]), "materials[0]"),
        ("BadMode", m(mode="multiply"), "materials[0].mode"),
        ("BasePng", m(base="tex/paint.png"), "materials[0].base"),
        ("BaseOutside", m(base="../paint.f45t"), "materials[0].base"),
        ("BaseMissing", m(base="tex/none.f45t"), "materials[0].base"),
        ("NormalMissing", m(normal="tex/none_n.f45t"), "materials[0].normal"),
        ("ColorShort", m(color=[1, 1]), "materials[0].color"),
        ("ColorOverOne", m(color=[1, 2, 1]), "materials[0].color"),
        ("NormalScaleText", m(normalScale="strong"), "materials[0].normalScale"),
    ]
    skins, skipped = [skin("FineSkin")], {}
    for key, make, path in cases:
        skins.append(make(key))
        skipped[key] = path
    skins.append({"id": "Bad Id", "name": "x", "items": ["A"], "materials": [{"material": "A", "color": [1, 1, 1]}]})
    skipped["skins[%d]" % (len(skins) - 1)] = "id"
    skins.append("NotAnObject")
    skipped["skins[%d]" % (len(skins) - 1)] = "skin"
    skins.append(skin("FineSkin"))
    skipped["skins[%d]" % (len(skins) - 1)] = "id"
    v8("skin_mistakes", [], skins, dict(ok([]), skins=["FineSkin"], skippedSkins=skipped))
    make_game_part_vectors(files, meshes, mats)


def game_part_item(iid="PartBox"):
    """a prop with a mesh of its own, one part of a game pistol, and a whole game item with its colliders"""
    it = cube_item(iid, vendo=False)
    it["nodes"] += [{"name": "Slide", "parent": "Body", "pos": [0, 0.06, 0], "gamePart": {"item": "G17Gen3", "part": "G17Gen3_Slide"}},
                    {"name": "Whole", "pos": [0, 0.2, 0], "gamePart": {"item": "extref://footlong.base/Modern1911", "colliders": True}}]
    return it


def make_game_part_vectors(files, meshes, mats):
    def v8(name, items, expected, min_reader=8):
        vector(name, doc(items, mats, meshes, version=8, minReader=min_reader), expected, files)

    v8("ok_game_parts", [game_part_item(), rail_item("PartRail", icon=False)], ok(["PartBox", "PartRail"]))
    # a game part needs minReader 8: an older TubeKit cannot draw it
    v8("game_part_min_reader", [game_part_item()], err("minReader"), min_reader=1)
    loud = game_part_item("LoudPart")
    loud["nodes"][1]["materials"] = ["Gray"]
    v8("game_part_warnings", [loud], ok(["LoudPart"], warnings=1))

    def g(**c):
        def f(iid):
            it = game_part_item(iid)
            gp = it["nodes"][1]["gamePart"]
            for k, val in c.items():
                if val is _REMOVE:
                    gp.pop(k)
                else:
                    gp[k] = val
            return it
        return f

    def node(**c):
        def f(iid):
            it = game_part_item(iid)
            it["nodes"][1].update(c)
            return it
        return f
    cases = [
        ("WithMesh", node(mesh=0, materials=["Gray"]), "nodes[1].gamePart"),
        ("WithPrimitive", node(primitive="cube", materials=["Gray"]), "nodes[1].gamePart"),
        ("NotObject", node(gamePart="G17Gen3"), "nodes[1].gamePart"),
        ("NoItem", g(item=_REMOVE), "nodes[1].gamePart.item"),
        ("ItemEmpty", g(item=""), "nodes[1].gamePart.item"),
        ("ItemWithSpace", g(item="G17 Gen3"), "nodes[1].gamePart.item"),
        ("PartLeadingSlash", g(part="/G17Gen3_Slide"), "nodes[1].gamePart.part"),
        ("PartTrailingSlash", g(part="G17Gen3_Slide/"), "nodes[1].gamePart.part"),
        ("PartNumber", g(part=3), "nodes[1].gamePart.part"),
        ("CollidersText", g(colliders="yes"), "nodes[1].gamePart.colliders"),
    ]
    items, skipped = [game_part_item("FinePart")], {}
    for key, make, path in cases:
        items.append(make(key))
        skipped[key] = path
    v8("game_part_mistakes", items, ok(["FinePart"], skipped))


# ---------------------------------------------------------------------------------------------- format 8: muzzle mounts
NARROW = "MuzzleThreaded_Narrow"


def muzzle_pistol(iid="ThreadedPistol"):
    """a pistol whose muzzle takes the template's types, the medium thread by its full ID, and a 13 mm thread, with a
    thread protector that hides while something is on the muzzle and a ring on a rail of its own that shows only then"""
    it = railed_pistol(iid)
    it["nodes"].append({"name": "Protector", "parent": "Barrel", "pos": [0, 0, 0.06], "mesh": 6, "materials": ["Steel"],
                        "mountCover": {"mount": "muzzle", "whileMounted": "hide"}})
    it["nodes"].append({"name": "Ring", "pos": [0, 0.05, 0.01], "mesh": 6, "materials": ["Steel"],
                        "mountCover": {"mount": "rail:Rail_Own", "whileMounted": "show"}})
    it["firearm"]["muzzleMounts"] = ["template", "extref://footlong.base/MuzzleThreaded_Medium"]
    it["firearm"]["muzzleThreadLength"] = 0.013
    return it


def make_muzzle_vectors():
    files, meshes, mats = template_files()

    def v8(name, items, expected, version=8):
        vector(name, doc(items, mats, meshes, version=version), expected, files)

    bare = firearm_item("BarePistol")
    bare["firearm"]["muzzleMounts"] = []
    least = firearm_item("CoverOnly")
    least["nodes"].append({"name": "Cap", "parent": "Barrel", "mountCover": {}})
    one = firearm_item("NarrowOnly")
    one["firearm"]["muzzleMounts"] = [NARROW]
    v8("ok_muzzle_mounts", [muzzle_pistol(), bare, least, one], ok(["ThreadedPistol", "BarePistol", "CoverOnly", "NarrowOnly"]))
    # below version 8: the list (or the length alone) and each cover ignored with a warning, the items read
    length_only = firearm_item("LengthOnly")
    length_only["firearm"]["muzzleThreadLength"] = 0.015
    v8("muzzle_mounts_in_version_7", [muzzle_pistol(), bare, length_only], ok(["ThreadedPistol", "BarePistol", "LengthOnly"], warnings=5), version=7)
    # a cover on a prop: ignored with a warning, the prop read
    prop = cube_item("CoveredCube", vendo=False)
    prop["nodes"][0]["mountCover"] = {"mount": "muzzle"}
    v8("muzzle_mount_warnings", [prop], ok(["CoveredCube"], warnings=1))

    def gun(**c):
        def f(iid):
            it = muzzle_pistol(iid)
            for k, val in c.items():
                if val is _REMOVE:
                    it["firearm"].pop(k)
                else:
                    it["firearm"][k] = val
            return it
        return f

    def cover(val):
        def f(iid):
            it = muzzle_pistol(iid)
            it["nodes"][-2]["mountCover"] = val
            return it
        return f
    cases = [
        ("MountsNotList", gun(muzzleMounts=NARROW), "firearm.muzzleMounts"),
        ("MountNumber", gun(muzzleMounts=[NARROW, 3]), "firearm.muzzleMounts[1]"),
        ("MountOwn", gun(muzzleMounts=["own:Thread"]), "firearm.muzzleMounts[0]"),
        ("MountWithSpace", gun(muzzleMounts=["Muzzle Thread"]), "firearm.muzzleMounts[0]"),
        ("MountEmpty", gun(muzzleMounts=[""]), "firearm.muzzleMounts[0]"),
        ("MountTwice", gun(muzzleMounts=[NARROW, NARROW]), "firearm.muzzleMounts[1]"),
        ("LengthZero", gun(muzzleThreadLength=0), "firearm.muzzleThreadLength"),
        ("LengthTooLong", gun(muzzleThreadLength=0.2), "firearm.muzzleThreadLength"),
        ("LengthText", gun(muzzleThreadLength="13 mm"), "firearm.muzzleThreadLength"),
        ("CoverNotObject", cover("muzzle"), "nodes[10].mountCover"),
        ("CoverBadMount", cover({"mount": "barrel"}), "nodes[10].mountCover.mount"),
        ("CoverRailNoName", cover({"mount": "rail:"}), "nodes[10].mountCover.mount"),
        ("CoverBadState", cover({"whileMounted": "flip"}), "nodes[10].mountCover.whileMounted"),
    ]
    items, skipped = [muzzle_pistol("FineMuzzle")], {}
    for key, make, path in cases:
        items.append(make(key))
        skipped[key] = path
    v8("muzzle_mistakes", items, ok(["FineMuzzle"], skipped))


# ---------------------------------------------------------------------------------------------- format 8: hands
def make_hands_vectors():
    files, meshes, mats = template_files()

    def v8(name, items, expected, version=8):
        vector(name, doc(items, mats, meshes, version=version), expected, files)

    def gun(iid, hands):
        it = firearm_item(iid)
        it["firearm"]["hands"] = hands
        return it
    # every control and every choice, in another order than the reader's, a null that keeps the template's, and an
    # empty object that changes nothing
    every = gun("EveryControl", {"hammer": "none", "magazineRelease": "right", "slideRelease": "left", "slideLock": "both", "carrierRelease": "left",
                                 "safety": "right", "selector": "left", "actionLock": "both", "cylinderRelease": "left",
                                 "ejector": None})
    righty = gun("RightRelease", {"magazineRelease": "right"})
    empty = gun("NoHands", {})
    v8("ok_hands", [every, righty, empty], ok(["EveryControl", "RightRelease", "NoHands"]))
    # a control TubeKit does not know: ignored with a warning, the rest read
    v8("hands_warnings", [gun("UnknownControl", {"magazineRelease": "left", "trigger": "left"})], ok(["UnknownControl"], warnings=1))
    # below version 8: ignored with one warning, the gun read
    v8("hands_in_version_7", [gun("OldHands", {"magazineRelease": "right", "safety": "left"}), empty], ok(["OldHands", "NoHands"], warnings=1), version=7)
    cases = [
        ("HandsNotObject", {"f": ["right"]}, "firearm.hands"),
        ("HandsText", {"f": "right"}, "firearm.hands"),
        ("HandWord", {"magazineRelease": "thumb"}, "firearm.hands.magazineRelease"),
        ("HandCase", {"safety": "Right"}, "firearm.hands.safety"),
        ("HandNumber", {"slideRelease": 2}, "firearm.hands.slideRelease"),
        ("HandList", {"selector": ["left"]}, "firearm.hands.selector"),
    ]
    items, skipped = [gun("FineHands", {"magazineRelease": "left"})], {}
    for key, hands, path in cases:
        items.append(gun(key, hands["f"] if "f" in hands else hands))
        skipped[key] = path
    v8("hands_mistakes", items, ok(["FineHands"], skipped))


# ---------------------------------------------------------------------------------------------- format 8: own motion
def make_motion_vectors():
    files, meshes, mats = template_files()

    def v8(name, items, expected, version=8):
        vector(name, doc(items, mats, meshes, version=version), expected, files)

    def gun(iid, *bound):
        it = firearm_item(iid)
        for k, (role, motion) in enumerate(bound):
            name = "Moving%d" % k
            it["nodes"].append({"name": name, "pos": [0, 0.01 * k, 0]})
            b = {"role": role, "node": name, "pivot": True}
            if motion is not None:
                b["motion"] = motion
            it["firearm"]["parts"].append(b)
        return it
    turn = {"type": "rotation", "axis": "x", "at": {"safe": 22, "fire": 0}}
    # a safety that turns, a trigger that slides with one position left out, a selector of every position in another
    # order, a hammer, a slide stop, a magazine catch, and a part with none
    every = gun("EveryMotion", ("safety", turn), ("trigger", {"type": "linear", "axis": "z", "at": {"pulled": -0.0096}}),
                ("selector", {"type": "rotation", "axis": "y", "at": {"auto": 90, "safe": 0, "burst": 60, "semi": 30}}),
                ("hammer", {"type": "rotation", "axis": "x", "at": {"down": 0, "back": -60}}),
                ("slideStop", {"type": "rotation", "axis": "x", "at": {"down": 0, "up": 3.863}}),
                ("magazineCatch", {"type": "linear", "axis": "x", "at": {"rest": 0, "pressed": 0.002}}),
                ("chargingHandle", None))
    v8("ok_part_motions", [every], ok(["EveryMotion"]))
    # a role that takes none, a part bound by name, and a position the role does not have: ignored with a warning each
    named = firearm_item("NamedMotion")
    named["firearm"]["parts"][2]["motion"] = turn
    v8("part_motion_warnings", [gun("StockMotion", ("stock", turn)), named,
                                gun("WrongPosition", ("trigger", {"type": "rotation", "axis": "x", "at": {"rest": 0, "safe": 5, "pulled": 12}}))],
       ok(["StockMotion", "NamedMotion", "WrongPosition"], warnings=3))
    # below version 8: ignored with one warning, the gun read
    v8("part_motion_in_version_7", [gun("OldMotion", ("safety", turn))], ok(["OldMotion"], warnings=1), version=7)
    cases = [
        ("MotionNotObject", [22], "firearm.parts[3].motion"),
        ("MotionNoType", {"axis": "x", "at": {"safe": 22}}, "firearm.parts[3].motion.type"),
        ("MotionScale", {"type": "scale", "axis": "x", "at": {"safe": 22}}, "firearm.parts[3].motion.type"),
        ("MotionAxisList", {"type": "rotation", "axis": [1, 0, 0], "at": {"safe": 22}}, "firearm.parts[3].motion.axis"),
        ("MotionNoAt", {"type": "rotation", "axis": "x"}, "firearm.parts[3].motion.at"),
        ("MotionAtList", {"type": "rotation", "axis": "x", "at": [0, 22]}, "firearm.parts[3].motion.at"),
        ("MotionText", {"type": "rotation", "axis": "x", "at": {"safe": "22"}}, "firearm.parts[3].motion.at.safe"),
        ("MotionTooFar", {"type": "rotation", "axis": "x", "at": {"safe": 400}}, "firearm.parts[3].motion.at.safe"),
        ("MotionTooLong", {"type": "linear", "axis": "z", "at": {"safe": 0.6}}, "firearm.parts[3].motion.at.safe"),
    ]
    items, skipped = [gun("FineMotion", ("safety", turn))], {}
    for key, motion, path in cases:
        items.append(gun(key, ("safety", motion)))
        skipped[key] = path
    v8("part_motion_mistakes", items, ok(["FineMotion"], skipped))


# ---------------------------------------------------------------------------------------------- format 9: materials
def nine_materials(mats):
    """the standard materials and one of each format 9 kind: lit transparent glass, a vertex colored ground, a decal, and
    two particle materials"""
    return mats + [{"id": "Glass", "color": [0.6, 0.8, 1, 0.35], "roughness": 0.1, "blend": "transparent", "lit": True},
                   {"id": "Ground", "base": "tex/gray.f45t", "vertexColors": 1},
                   {"id": "Sticker", "base": "tex/gray.f45t", "blend": "transparent", "lit": True, "decal": 3},
                   {"id": "Spark", "color": [1, 0.8, 0.4, 1], "emission": [2, 1, 0.2], "blend": "additive",
                    "particle": {"flipbookBlending": True, "cameraFade": [0.2, 1.5]}},
                   {"id": "Chip", "cutout": 0.4, "twoSided": True, "particle": {}},
                   {"id": "Smoke", "base": "tex/gray.f45t", "blend": "transparent", "particle": None, "decal": None, "lit": False, "vertexColors": 0}]


def make_material_nine_vectors(files, meshes, mats):
    def v9(name, materials, expected, version=9):
        vector(name, doc([cube_item()], materials, meshes, version=version), expected, files)
    v9("ok_materials_nine", nine_materials(mats), ok(["TestCube"]))
    # below version 9: each field ignored with a warning, the package read
    v9("materials_nine_in_version_8", nine_materials(mats), ok(["TestCube"], warnings=8), version=8)
    # a field that does not apply to the material's kind: ignored with a warning each
    v9("materials_nine_warnings", mats + [
        {"id": "LitOpaque", "lit": True},
        {"id": "LitGlow", "blend": "additive", "lit": True},
        {"id": "OpaqueDecal", "cutout": 0.5, "decal": 1},
        {"id": "TintedGlow", "blend": "transparent", "vertexColors": 0.5},
        {"id": "LitParticle", "blend": "transparent", "lit": True, "decal": 2, "vertexColors": 1, "particle": {}}], ok(["TestCube"], warnings=7))
    one = mats[0]
    for name, change, path in (
            ("err_material_lit", {"lit": "yes"}, "materials[0].lit"),
            ("err_material_vertex_colors", {"vertexColors": 1.5}, "materials[0].vertexColors"),
            ("err_material_decal_order", {"blend": "transparent", "decal": 31}, "materials[0].decal"),
            ("err_material_decal_fraction", {"blend": "transparent", "decal": 1.5}, "materials[0].decal"),
            ("err_material_particle", {"particle": True}, "materials[0].particle"),
            ("err_material_particle_flipbook", {"particle": {"flipbookBlending": 1}}, "materials[0].particle.flipbookBlending"),
            ("err_material_particle_fade", {"particle": {"cameraFade": [2, 1]}}, "materials[0].particle.cameraFade"),
            ("err_material_particle_fade_size", {"particle": {"cameraFade": [1]}}, "materials[0].particle.cameraFade")):
        v9(name, [dict(one, **change)] + mats[1:], err(path))


# ---------------------------------------------------------------------------------------------- materials and sounds
MATERIAL_CASES = [
    ("opaque, no maps", {}, {"shader": "standard", "keywords": ["_BASEALPHAMODE_PBRMAP", "_NORMALMAP"], "queue": 2000, "renderType": "Opaque",
                             "flatNormal": True, "madePacked": True, "droppedEmission": False,
                             "floats": {"_Cull": 2, "_BASEALPHAMODE": 2, "_AlphaClip": 0, "_EMISSION": 0, "_ZWrite": 1}}),
    ("opaque, every map", {"hasBase": True, "hasNormal": True, "hasPacked": True},
     {"shader": "standard", "keywords": ["_BASEALPHAMODE_PBRMAP", "_NORMALMAP"], "queue": 2000, "renderType": "Opaque",
      "flatNormal": False, "madePacked": False, "droppedEmission": False, "floats": {}}),
    ("emissive", {"emission": [1, 0.5, 0]}, {"shader": "standard", "keywords": ["_BASEALPHAMODE_PBRMAP", "_EMISSION", "_NORMALMAP"], "queue": 2000,
                                             "renderType": "Opaque", "flatNormal": True, "madePacked": True, "droppedEmission": False,
                                             "floats": {"_EMISSION": 1, "_EmissionIntensity": 1}}),
    ("black emission is none", {"emission": [0, 0, 0], "hasEmissionMap": True},
     {"shader": "standard", "keywords": ["_BASEALPHAMODE_PBRMAP", "_NORMALMAP"], "queue": 2000, "renderType": "Opaque",
      "flatNormal": True, "madePacked": True, "droppedEmission": False, "floats": {"_EMISSION": 0}}),
    ("cut-out, two-sided", {"cutout": 0.5, "twoSided": True},
     {"shader": "standard", "keywords": ["_ALPHATEST_ON", "_BASEALPHAMODE_PBRMAP", "_NORMALMAP"], "queue": 2450, "renderType": "TransparentCutout",
      "flatNormal": True, "madePacked": True, "droppedEmission": False,
      "floats": {"_Cull": 0, "_Cutoff": 0.5, "_AlphaClip": 1, "_AlphaToMask": 1, "_QueueControl": 1}}),
    ("cut-out and emissive: no emission", {"cutout": 0.3, "emission": [1, 1, 1]},
     {"shader": "standard", "keywords": ["_ALPHATEST_ON", "_BASEALPHAMODE_PBRMAP", "_NORMALMAP"], "queue": 2450, "renderType": "TransparentCutout",
      "flatNormal": True, "madePacked": True, "droppedEmission": True, "floats": {"_EMISSION": 0, "_Cutoff": 0.3}}),
    ("additive glow", {"blend": "additive"}, {"shader": "glow", "keywords": ["_SURFACE_TYPE_TRANSPARENT"], "queue": 3000, "renderType": "Transparent",
                                              "flatNormal": False, "madePacked": False, "droppedEmission": False,
                                              "floats": {"_Surface": 1, "_Blend": 2, "_SrcBlend": 5, "_DstBlend": 1, "_ZWrite": 0, "_Cull": 2}}),
    ("transparent glow, two-sided", {"blend": "transparent", "twoSided": True, "cutout": 0.5},
     {"shader": "glow", "keywords": ["_SURFACE_TYPE_TRANSPARENT"], "queue": 3000, "renderType": "Transparent",
      "flatNormal": False, "madePacked": False, "droppedEmission": False, "floats": {"_Blend": 0, "_DstBlend": 10, "_Cull": 0}}),
    # format 9
    ("lit transparent", {"blend": "transparent", "lit": True},
     {"shader": "standard", "keywords": ["_ALPHAPREMULTIPLY_ON", "_BASEALPHAMODE_PBRMAP", "_NORMALMAP", "_SURFACE_TYPE_TRANSPARENT"], "queue": 3000,
      "renderType": "Transparent", "flatNormal": True, "madePacked": True, "droppedEmission": False,
      "floats": {"_Surface": 1, "_SrcBlend": 1, "_DstBlend": 10, "_SrcBlendAlpha": 1, "_DstBlendAlpha": 10, "_ZWrite": 0, "_Cull": 2,
                 "_AlphaClip": 0, "_VertexColorStrength": 0}}),
    ("lit transparent decal, emissive and cut out: neither", {"blend": "transparent", "lit": True, "decal": 4, "emission": [1, 0, 0], "cutout": 0.5,
                                                              "hasNormal": True, "twoSided": True},
     {"shader": "standard", "keywords": ["_BASEALPHAMODE_ALPHAROUGH", "_SURFACE_TYPE_TRANSPARENT"], "queue": 2464,
      "renderType": "Transparent", "flatNormal": False, "madePacked": True, "droppedEmission": True, "roughMetalVector": True,
      "floats": {"_EMISSION": 0, "_AlphaClip": 0, "_Cull": 0, "_SrcBlend": 5, "_DstBlend": 10}}),
    ("lit transparent with vertex colors", {"blend": "transparent", "lit": True, "vertexColors": 0.5},
     {"shader": "standard", "keywords": ["_ALPHAPREMULTIPLY_ON", "_BASEALPHAMODE_PBRMAP", "_NORMALMAP", "_SURFACE_TYPE_TRANSPARENT"], "queue": 3000,
      "renderType": "Transparent", "flatNormal": True, "madePacked": True, "droppedEmission": False, "floats": {"_VertexColorStrength": 0.5}}),
    ("opaque with vertex colors", {"vertexColors": 1},
     {"shader": "standard", "keywords": ["_BASEALPHAMODE_PBRMAP", "_NORMALMAP"], "queue": 2000, "renderType": "Opaque",
      "flatNormal": True, "madePacked": True, "droppedEmission": False, "floats": {"_VertexColorStrength": 1, "_ZWrite": 1}}),
    ("cut-out with vertex colors", {"vertexColors": 0.25, "cutout": 0.5},
     {"shader": "standard", "keywords": ["_ALPHATEST_ON", "_BASEALPHAMODE_PBRMAP", "_NORMALMAP"], "queue": 2450, "renderType": "TransparentCutout",
      "flatNormal": True, "madePacked": True, "droppedEmission": False, "floats": {"_VertexColorStrength": 0.25}}),
    ("glow decal", {"blend": "additive", "decal": 2},
     {"shader": "glow", "keywords": ["_SURFACE_TYPE_TRANSPARENT"], "queue": 2462, "renderType": "Transparent",
      "flatNormal": False, "madePacked": False, "droppedEmission": False, "floats": {"_DstBlend": 1}}),
    ("particle, alpha", {"blend": "transparent", "particle": {}},
     {"shader": "particle", "keywords": ["_SURFACE_TYPE_TRANSPARENT"], "queue": 3000, "renderType": "Transparent",
      "flatNormal": False, "madePacked": False, "droppedEmission": False,
      "floats": {"_Surface": 1, "_Blend": 0, "_SrcBlend": 5, "_DstBlend": 10, "_ZWrite": 0, "_AlphaClip": 0, "_FlipbookBlending": 0,
                 "_CameraFadingEnabled": 0, "_SoftParticlesEnabled": 0, "_Cull": 2}}),
    ("particle, additive, emissive, flip-book, camera fade", {"blend": "additive", "emission": [1, 0.5, 0],
                                                             "particle": {"flipbookBlending": True, "cameraFade": [0.5, 2]}},
     {"shader": "particle", "keywords": ["_EMISSION", "_FADING_ON", "_FLIPBOOKBLENDING_ON", "_SURFACE_TYPE_TRANSPARENT"], "queue": 3000,
      "renderType": "Transparent", "flatNormal": False, "madePacked": False, "droppedEmission": False,
      "floats": {"_Blend": 2, "_DstBlend": 1, "_DstBlendAlpha": 1, "_FlipbookBlending": 1, "_CameraFadingEnabled": 1,
                 "_CameraNearFadeDistance": 0.5, "_CameraFarFadeDistance": 2}}),
    ("particle, opaque, cut out, two-sided", {"cutout": 0.3, "twoSided": True, "particle": {}},
     {"shader": "particle", "keywords": ["_ALPHATEST_ON"], "queue": 2450, "renderType": "TransparentCutout",
      "flatNormal": False, "madePacked": False, "droppedEmission": False,
      "floats": {"_Surface": 0, "_SrcBlend": 1, "_DstBlend": 0, "_ZWrite": 1, "_AlphaClip": 1, "_Cutoff": 0.3, "_Cull": 0}}),
    ("particle, opaque", {"particle": {}},
     {"shader": "particle", "keywords": [], "queue": 2000, "renderType": "Opaque",
      "flatNormal": False, "madePacked": False, "droppedEmission": False, "floats": {"_Surface": 0, "_ZWrite": 1, "_DstBlendAlpha": 0}}),
]

WAV_CASES = [
    ("pcm16 mono", dict(bits=16), 1, 22050),
    ("pcm8 stereo", dict(bits=8, channels=2), 2, 22050),
    ("pcm24 mono 48k", dict(bits=24, rate=48000), 1, 48000),
    ("pcm32 mono", dict(bits=32), 1, 22050),
    ("float32 stereo", dict(bits=32, fmt=3, channels=2), 2, 22050),
    ("extensible pcm16", dict(bits=16, extensible=True), 1, 22050),
]


def make_material_vectors():
    write_json(VECTORS, "materials.json", {"cases": [{"name": n, "input": i, "expect": e} for n, i, e in MATERIAL_CASES]})


def make_wav_vectors():
    sig = [0.0, 0.5, -0.5, 0.25, -0.25, 0.75, -0.75, 0.1]
    out = []
    for name, kw, ch, rate in WAV_CASES:
        fname = "wav/" + name.replace(" ", "_") + ".wav"
        write(VECTORS, fname, wav(sig, **kw))
        out.append({"name": name, "file": fname, "channels": ch, "rate": rate, "frames": len(sig) // ch, "samples": sig})
    good = wav(sig)
    bad = {"wav/not_riff.wav": b"RIFX" + b"\0" * 40, "wav/no_data.wav": good[:36],
           "wav/adpcm.wav": good[:20] + struct.pack("<H", 2) + good[22:]}
    for fname, data in bad.items():
        write(VECTORS, fname, data)
        out.append({"name": fname, "file": fname, "error": True})
    write_json(VECTORS, "wav.json", {"cases": out})


# ---------------------------------------------------------------------------------------------- the test mod's package
def make_looks_package():
    """format 9: an item of quads facing -z for the in-game test of the materials' looks: lit transparent glass over a
    green glow backdrop, a quad with a red half and a blue half of vertex colors (and the same with tangents and second
    UVs), the same quad with vertex colors off, an orange glow, a decal of draw order 3, and two particle materials"""
    if os.path.isdir(LOOKS_PACKAGE):
        shutil.rmtree(LOOKS_PACKAGE)
    plain, pe = quad_mesh(0.2, 0.2)
    big, be = quad_mesh(0.3, 0.3)
    # red on the left half, blue on the right, with a hard edge: each half is its color all across
    tinted, te = halves_mesh(0.2, 0.2, [255, 0, 0, 255], [0, 0, 255, 255])
    small, se = quad_mesh(0.1, 0.1)
    # the same tinted quad with tangents and second UVs, as a model's mesh: the game draws its colors either way
    full, fe = halves_mesh(0.2, 0.2, [255, 0, 0, 255], [0, 0, 255, 255], full=True)
    bin_, meshes = pack_meshes([(0, "Quad", plain, pe), (1, "Backdrop", big, be), (2, "TintedQuad", tinted, te), (3, "SmallQuad", small, se),
                                (4, "TintedFullQuad", full, fe)])
    write(LOOKS_PACKAGE, "meshes.bin", bin_)
    mats = [{"id": "Glass", "color": [1, 1, 1, 0.5], "roughness": 0.5, "blend": "transparent", "lit": True},
            {"id": "Backdrop", "color": [0, 1, 0, 1], "blend": "transparent"},
            # a mid gray, so the lit quads read about 180 of 255 and never clip
            {"id": "Tinted", "color": [0.55, 0.55, 0.55], "roughness": 0.8, "vertexColors": 1},
            {"id": "Untinted", "color": [0.55, 0.55, 0.55], "roughness": 0.8},
            {"id": "Glow", "color": [1, 0.5, 0, 1], "blend": "transparent"},
            {"id": "Sticker", "color": [1, 1, 1, 0.8], "roughness": 0.9, "blend": "transparent", "lit": True, "decal": 3},
            {"id": "Chip", "cutout": 0.4, "particle": {}},
            {"id": "Spark", "emission": [1, 0.6, 0.2], "blend": "additive", "particle": {"flipbookBlending": True, "cameraFade": [0.2, 1.5]}}]

    def quad(name, mesh, mat, x, y, z=0.0):
        return {"name": name, "parent": "Root", "mesh": mesh, "materials": [mat], "pos": [x, y, z]}
    item = {"id": "TestLooks", "kind": "prop", "name": "Test Looks", "mass": 1.0, "kinematic": True, "grab": None,
            "nodes": [{"name": "Root", "colliders": [{"shape": "box", "center": [0, 0, 0.1], "size": [0.9, 0.6, 0.02]}]},
                      quad("Backdrop", 1, "Backdrop", -0.3, 0.0, 0.05), quad("Glass", 0, "Glass", -0.3, 0.0),
                      quad("Tinted", 2, "Tinted", 0.0, 0.0), quad("Untinted", 2, "Untinted", 0.0, -0.22), quad("TintedFull", 4, "Tinted", 0.0, 0.22),
                      quad("Glow", 0, "Glow", 0.3, 0.0),
                      quad("Sticker", 3, "Sticker", 0.3, -0.22), quad("Chip", 3, "Chip", -0.3, -0.22), quad("Spark", 3, "Spark", -0.15, -0.22)]}
    d = doc([item], mats, meshes, sounds=[], version=9)
    d["source"] = "made up for TubeKit's in-game test of the materials of format 9"
    write_json(LOOKS_PACKAGE, "items.json", d)


def make_mod_package():
    if os.path.isdir(MOD_PACKAGE):
        shutil.rmtree(MOD_PACKAGE)
    files, meshes, mats = standard_files()
    for n, data in files.items():
        write(MOD_PACKAGE, n, data)
    write(MOD_PACKAGE, "icons/TestRailBlock.png", png_gray(16, 8))
    d = doc([cube_item(), rail_item(), light_item()], mats, meshes)
    d["source"] = "made up for TubeKit's in-game item tests"
    write_json(MOD_PACKAGE, "items.json", d)


def main():
    make_vectors()
    make_material_vectors()
    make_wav_vectors()
    make_mod_package()
    make_looks_package()
    n = len([d for d in os.listdir(VECTORS) if os.path.isdir(os.path.join(VECTORS, d)) and d != "wav"])
    print("wrote %d package vectors, %d material cases, %d sound cases, and the test mod's package" % (n, len(MATERIAL_CASES), len(WAV_CASES) + 3))


if __name__ == "__main__":
    main()
