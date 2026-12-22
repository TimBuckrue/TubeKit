"""Meshes: reading a Unity mesh (any submeshes, only the vertices they use, optionally moved into another space) and
TubeKit's mesh blob, the format ModImport.Mesh and MeshLayout read.

Mesh blob, version 1 (little endian, each section starts on a 4-byte boundary, in this order):
    positions   float32 x3 per vertex                                      always
    normals     int8 x4 per vertex (snorm: x, y, z, 0)                     flags & 1
    tangents    int8 x4 per vertex (snorm: x, y, z, w = +127 or -127)      flags & 2
    uv0         float32 x2 per vertex                                      flags & 4
    uv1         float32 x2 per vertex                                      flags & 8
    colors      uint8 x4 per vertex (RGBA)                                 flags & 32
    indices     uint16, or uint32 when flags & 16, every submesh back to back, padded to 4 bytes
Flag 64 asks the reader to compute tangents. Flag 128 is reserved for skinning (bone weights): no writer sets it in
version 1, and a reader that meets it refuses the mesh. The layout record beside the blob (MeshLayout, or a mesh entry
of items.json) gives the vertex count, the index count, the flags, each submesh as [first index, index count], and
the bounds as [min x, y, z, max x, y, z]."""
import array
import hashlib
import math
import struct

from . import math as umath

F_NORMALS, F_TANGENTS, F_UV0, F_UV1, F_IDX32, F_COLOR, F_RECALC_TAN, F_SKIN = 1, 2, 4, 8, 16, 32, 64, 128
KNOWN_FLAGS = F_NORMALS | F_TANGENTS | F_UV0 | F_UV1 | F_IDX32 | F_COLOR | F_RECALC_TAN


class MeshData:
    """a mesh in plain lists: pos, nrm, tan (x, y, z, w), uv0, uv1, col (RGBA 0..1), subs (one flat triangle index list
    per submesh), name. uv1_out and col_out are what pack writes when keep_uv1 or keep_colors are not given."""
    __slots__ = ("pos", "nrm", "tan", "uv0", "uv1", "col", "subs", "name", "uv1_out", "col_out", "recalc_tan", "layer_of")

    def __init__(self):
        self.pos, self.nrm, self.tan, self.uv0, self.uv1, self.col = [], None, None, None, None, None
        self.subs = []
        self.name = ""
        self.uv1_out = None
        self.col_out = None
        self.recalc_tan = False
        self.layer_of = None

    @property
    def vcount(self):
        return len(self.pos)

    @property
    def tris(self):
        return sum(len(s) // 3 for s in self.subs)


class MeshCache:
    """UnityPy's processed mesh readers, one per source mesh"""

    def __init__(self):
        self.h = {}

    def get(self, obj):
        from UnityPy.helpers.MeshHelper import MeshHandler
        k = (obj.assets_file.name, obj.path_id)
        if k not in self.h:
            mesh = obj.read()
            hd = MeshHandler(mesh)
            hd.process()
            subs = []
            for s in mesh.m_SubMeshes:
                first = s.firstByte // (2 if hd.m_Use16BitIndices else 4)
                subs.append(dict(first=first, count=s.indexCount, topology=int(s.topology),
                                 fv=getattr(s, "firstVertex", 0), vc=getattr(s, "vertexCount", 0)))
            skinned = bool(getattr(mesh, "m_BindPose", None))
            self.h[k] = (mesh.m_Name, hd, subs, skinned)
        return self.h[k][:3]

    def is_skinned(self, obj):
        self.get(obj)
        return self.h[(obj.assets_file.name, obj.path_id)][3]


def extract(cache, obj, sub_first=None, sub_count=None, matrix=None, want_colors=False, want_uv1=False):
    """MeshData for submeshes [sub_first, sub_first + sub_count) of a mesh (all when None), with only the vertices they
    use, moved by matrix when given (positions, normals, tangents, and the winding flipped for a mirrored matrix)"""
    name, hd, subs = cache.get(obj)
    if sub_first is None:
        sub_first, sub_count = 0, len(subs)
    chosen = subs[sub_first:sub_first + sub_count]
    ib = hd.m_IndexBuffer
    idx_lists = []
    used_min, used_max = None, None
    for s in chosen:
        if s["topology"] != 0:          # triangles only
            idx_lists.append([])
            continue
        lst = list(ib[s["first"]:s["first"] + s["count"]])
        if lst:
            mn, mx = min(lst), max(lst)
            used_min = mn if used_min is None else min(used_min, mn)
            used_max = mx if used_max is None else max(used_max, mx)
        idx_lists.append(lst)
    md = MeshData()
    md.name = name
    if used_min is None:
        md.subs = idx_lists
        return md
    base, end = used_min, used_max + 1
    md.pos = [tuple(v[:3]) for v in hd.m_Vertices[base:end]]
    if hd.m_Normals:
        md.nrm = [tuple(n[:3]) for n in hd.m_Normals[base:end]]
    if hd.m_Tangents:
        md.tan = [tuple(t[:4]) for t in hd.m_Tangents[base:end]]
    if hd.m_UV0:
        md.uv0 = [tuple(u[:2]) for u in hd.m_UV0[base:end]]
    if want_uv1 and hd.m_UV1:
        md.uv1 = [tuple(u[:2]) for u in hd.m_UV1[base:end]]
    if want_colors and hd.m_Colors:
        md.col = [tuple(c[:4]) for c in hd.m_Colors[base:end]]
    md.subs = [[i - base for i in lst] for lst in idx_lists]
    if matrix is not None:
        transform(md, matrix)
    return md


def transform(md, m):
    md.pos = [umath.point(m, p) for p in md.pos]
    nm = umath.normal_matrix(m)
    if md.nrm:
        md.nrm = [umath.normalize(umath.vector(nm, n)) for n in md.nrm]
    mirrored = umath.det3(m) < 0
    if md.tan:
        sgn = -1.0 if mirrored else 1.0
        md.tan = [umath.normalize(umath.vector(m, t[:3])) + (t[3] * sgn,) for t in md.tan]
    if mirrored:
        for lst in md.subs:
            for i in range(0, len(lst) - 2, 3):
                lst[i + 1], lst[i + 2] = lst[i + 2], lst[i + 1]


def box(center, size, name="Box"):
    """a closed box mesh (8 corners, 12 triangles), for colliders that a format cannot place with a rotation"""
    cx, cy, cz = center
    hx, hy, hz = size[0] / 2.0, size[1] / 2.0, size[2] / 2.0
    md = MeshData()
    md.name = name
    md.pos = [(cx + sx * hx, cy + sy * hy, cz + sz * hz) for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)]
    q = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    idx = []
    for a, b, c, d in q:
        idx += [a, b, c, a, c, d]
    md.subs = [idx]
    return md


def bounds(pos):
    if not pos:
        return [0, 0, 0, 0, 0, 0]
    xs = [p[0] for p in pos]
    ys = [p[1] for p in pos]
    zs = [p[2] for p in pos]
    return [min(xs), min(ys), min(zs), max(xs), max(ys), max(zs)]


def _snorm8(vals):
    out = array.array("b")
    for v in vals:
        q = int(round(v * 127.0))
        out.append(127 if q > 127 else (-127 if q < -127 else q))
    return out


def pack(md, keep_normals=True, keep_tangents=True, keep_uv=True, keep_uv1=None, keep_colors=None):
    """-> (flags, blob bytes, submesh ranges [[first, count]], bounds). keep_uv1 and keep_colors: True writes md.uv1
    and md.col, None writes md.uv1_out and md.col_out when they are set (the extractor's own second set and tint)"""
    v = md.vcount
    flags = 0
    parts = [array.array("f", [c for p in md.pos for c in p]).tobytes()]
    if keep_normals and md.nrm and len(md.nrm) == v:
        flags |= F_NORMALS
        parts.append(_snorm8([c for n in md.nrm for c in (n[0], n[1], n[2], 0.0)]).tobytes())
    if keep_tangents and md.tan and len(md.tan) == v:
        flags |= F_TANGENTS
        parts.append(_snorm8([c for t in md.tan for c in (t[0], t[1], t[2], 1.0 if t[3] >= 0 else -1.0)]).tobytes())
    if keep_uv and md.uv0 and len(md.uv0) == v:
        flags |= F_UV0
        parts.append(array.array("f", [c for u in md.uv0 for c in u]).tobytes())
    uv1 = md.uv1 if keep_uv1 else (md.uv1_out if keep_uv1 is None else None)
    if keep_uv and uv1 and len(uv1) == v:
        flags |= F_UV1
        parts.append(array.array("f", [c for u in uv1 for c in u]).tobytes())
    col = md.col if keep_colors else (md.col_out if keep_colors is None else None)
    if col and len(col) == v:
        flags |= F_COLOR
        parts.append(bytes(max(0, min(255, int(round(c * 255)))) for cc in col for c in cc))
    if getattr(md, "recalc_tan", False):
        flags |= F_RECALC_TAN
    big = v > 65535
    if big:
        flags |= F_IDX32
    ranges, start = [], 0
    allidx = array.array("I" if big else "H")
    for lst in md.subs:
        allidx.extend(lst)
        ranges.append([start, len(lst)])
        start += len(lst)
    ib = allidx.tobytes()
    if len(ib) % 4:
        ib += b"\0\0"
    parts.append(ib)
    return flags, b"".join(parts), ranges, bounds(md.pos)


def section_offsets(v, flags, nidx):
    """{section: byte offset} and the blob's length for a layout (the C# reader computes the same)"""
    o, out = 0, {"pos": 0}
    o += 12 * v
    for name, f, size in (("nrm", F_NORMALS, 4), ("tan", F_TANGENTS, 4), ("uv0", F_UV0, 8), ("uv1", F_UV1, 8),
                          ("col", F_COLOR, 4)):
        if flags & f:
            out[name] = o
            o += size * v
    out["idx"] = o
    o += nidx * (4 if flags & F_IDX32 else 2)
    o += (-o) % 4
    return out, o


def unpack(blob, v, flags, nidx):
    """the inverse of pack (for checks): a dict of lists"""
    if flags & ~KNOWN_FLAGS:
        raise ValueError("unknown mesh flags %d" % (flags & ~KNOWN_FLAGS))
    off, need = section_offsets(v, flags, nidx)
    if len(blob) < need - 2:
        raise ValueError(f"the blob has {len(blob)} bytes, the layout needs {need}")
    pos = struct.unpack_from("<%df" % (3 * v), blob, 0)
    out = {"pos": [pos[i:i + 3] for i in range(0, len(pos), 3)]}
    if flags & F_NORMALS:
        n = struct.unpack_from("<%db" % (4 * v), blob, off["nrm"])
        out["nrm"] = [tuple(c / 127.0 for c in n[i:i + 3]) for i in range(0, len(n), 4)]
    if flags & F_TANGENTS:
        t = struct.unpack_from("<%db" % (4 * v), blob, off["tan"])
        out["tan"] = [tuple(c / 127.0 for c in t[i:i + 4]) for i in range(0, len(t), 4)]
    if flags & F_UV0:
        u = struct.unpack_from("<%df" % (2 * v), blob, off["uv0"])
        out["uv0"] = [u[i:i + 2] for i in range(0, len(u), 2)]
    if flags & F_UV1:
        u = struct.unpack_from("<%df" % (2 * v), blob, off["uv1"])
        out["uv1"] = [u[i:i + 2] for i in range(0, len(u), 2)]
    if flags & F_COLOR:
        o = off["col"]
        out["col"] = [tuple(c / 255.0 for c in blob[o + 4 * i:o + 4 * i + 4]) for i in range(v)]
    out["idx"] = list(struct.unpack_from("<%d%s" % (nidx, "I" if flags & F_IDX32 else "H"), blob, off["idx"]))
    return out


def check_blob(blob, v, flags, nidx, subs, bnd=None):
    """problems of one blob against its layout ([] when none)"""
    problems = []
    try:
        u = unpack(blob, v, flags, nidx)
    except Exception as e:
        return [str(e)]
    if u["idx"] and max(u["idx"]) >= v:
        problems.append(f"index {max(u['idx'])} is not below its {v} vertices")
    if sum(s[1] for s in subs) != nidx:
        problems.append("the submeshes do not add up to its index count")
    for s in subs:
        if s[0] < 0 or s[1] < 0 or s[0] + s[1] > nidx or s[1] % 3:
            problems.append(f"submesh {s} is out of range or not whole triangles")
    if any(not math.isfinite(c) for p in u["pos"] for c in p):
        problems.append("a position is not a finite number")
    if bnd is not None and v:
        b = bounds(u["pos"])
        if any(abs(b[k] - bnd[k]) > 1e-3 for k in range(6)):
            problems.append("its bounds differ from the layout's")
    return problems


def digest(blob):
    return hashlib.sha1(blob).hexdigest()


def area_xz(md):
    a = 0.0
    P = md.pos
    for lst in md.subs:
        for i in range(0, len(lst) - 2, 3):
            p0, p1, p2 = P[lst[i]], P[lst[i + 1]], P[lst[i + 2]]
            a += abs((p1[0] - p0[0]) * (p2[2] - p0[2]) - (p2[0] - p0[0]) * (p1[2] - p0[2])) * 0.5
    return a


def fix_normals(md):
    """normals for a mesh that has none, from its triangles, weighted by area"""
    acc = [[0.0, 0.0, 0.0] for _ in md.pos]
    P = md.pos
    for lst in md.subs:
        for i in range(0, len(lst) - 2, 3):
            a, b, c = lst[i], lst[i + 1], lst[i + 2]
            e1 = [P[b][k] - P[a][k] for k in range(3)]
            e2 = [P[c][k] - P[a][k] for k in range(3)]
            n = (e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0])
            for vi in (a, b, c):
                for k in range(3):
                    acc[vi][k] += n[k]
    md.nrm = [umath.normalize(n) if math.sqrt(sum(x * x for x in n)) > 0 else (0.0, 1.0, 0.0) for n in acc]
