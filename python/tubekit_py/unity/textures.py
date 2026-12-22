"""Textures: a Unity Texture2D or Cubemap to GPU-ready data the game uploads as it is (LoadRawTextureData and
SetPixelData), and TubeKit's two texture files.

Kept as they are: BC1 (DXT1), BC3 (DXT5), BC4, BC5, BC6H, BC7, RGB24, RGBA32, and Alpha8. Unpacked and given mips:
crunched BC1 and BC3 (in a child process). Swizzled: ARGB32 to RGBA32. Anything else UnityPy can decode becomes
RGBA32 with a full mip chain.

Texture file, version 1 (".f45t", 28-byte header, little endian):
    "F45T", u16 version 1, u16 flags (1 = linear), u32 width, u32 height, u32 Unity TextureFormat, u32 mip count,
    u32 data length, then the data, mip 0 first, rows bottom up (Unity's own layout)
Cubemap file, version 1 (".f45c", 24-byte header):
    "F45C", u16 version 1, u16 flags (1 = linear), u32 face size, u32 Unity TextureFormat, u32 mip count, u32 bytes per
    face (all its mips), then six faces in the order +X, -X, +Y, -Y, +Z, -Z, each mip 0 first
The magic numbers are the original mod's, kept so its caches read as they are."""
import os
import struct
import subprocess
import sys

ALPHA8, RGB24, RGBA32, ARGB32 = 1, 3, 4, 5
DXT1, DXT5, BC6H, BC7, BC4, BC5, DXT1C, DXT5C = 10, 12, 24, 25, 26, 27, 28, 29
BLOCK = {DXT1: 8, DXT5: 16, BC6H: 16, BC7: 16, BC4: 8, BC5: 16}
PIXEL = {RGB24: 3, RGBA32: 4, ARGB32: 4, ALPHA8: 1}
NAMES = {DXT1: "DXT1", DXT5: "DXT5", BC6H: "BC6H", BC7: "BC7", BC4: "BC4", BC5: "BC5", DXT1C: "DXT1Crunched",
         DXT5C: "DXT5Crunched", RGB24: "RGB24", RGBA32: "RGBA32", ARGB32: "ARGB32", ALPHA8: "Alpha8"}
# the formats a texture file may hold (what the game's loader accepts)
LOADABLE = {DXT1, DXT5, BC6H, BC7, BC4, BC5, RGB24, RGBA32, ALPHA8}

HEADER_T, HEADER_C = 28, 24

# folders whose .resS and .resource stream files are read straight from disk (the first game's data folder)
STREAM_DIRS = []


def add_stream_dir(d):
    if d and d not in STREAM_DIRS:
        STREAM_DIRS.append(d)


def level_size(fmt, w, h):
    w, h = max(1, w), max(1, h)
    if fmt in BLOCK:
        return ((w + 3) // 4) * ((h + 3) // 4) * BLOCK[fmt]
    if fmt in PIXEL:
        return w * h * PIXEL[fmt]
    raise ValueError("format %s has no known size" % fmt)


def chain_size(fmt, w, h, mips):
    return sum(level_size(fmt, w >> i, h >> i) for i in range(mips))


def full_mips(w, h):
    n, m = 1, max(w, h)
    while m > 1:
        m >>= 1
        n += 1
    return n


def read_stream(path, offset, size, assets_file=None):
    """bytes of a .resS or .resource stream. From the file on disk when it is in a known folder (UnityPy's shared
    stream readers have returned wrong bytes in a long run), else through UnityPy (streams inside a bundle)."""
    name = path.replace("\\", "/").split("/")[-1]
    for d in STREAM_DIRS:
        p = os.path.join(d, name)
        if os.path.isfile(p):
            with open(p, "rb") as f:
                f.seek(offset)
                data = f.read(size)
            if len(data) != size:
                raise IOError(f"{name}: wanted {size} bytes at {offset}, got {len(data)}")
            return data
    from UnityPy.helpers.ResourceReader import get_resource_data
    return bytes(get_resource_data(path, assets_file, offset, size))


def raw_data(tex):
    """the texture's bytes, inline or from its stream file"""
    sd = getattr(tex, "m_StreamData", None)
    if sd is not None and sd.path:
        return read_stream(sd.path, sd.offset, sd.size, tex.object_reader.assets_file)
    return bytes(tex.image_data)


def decode_level(fmt, data, w, h):
    """one level to a PIL RGBA image, rows in Unity's order"""
    import texture2ddecoder
    from PIL import Image
    if fmt == DXT1:
        b = texture2ddecoder.decode_bc1(data, w, h)
    elif fmt == DXT5:
        b = texture2ddecoder.decode_bc3(data, w, h)
    elif fmt == BC7:
        b = texture2ddecoder.decode_bc7(data, w, h)
    elif fmt == BC4:
        b = texture2ddecoder.decode_bc4(data, w, h)
    elif fmt == BC5:
        b = texture2ddecoder.decode_bc5(data, w, h)
    elif fmt == RGB24:
        return Image.frombytes("RGB", (w, h), data[:w * h * 3]).convert("RGBA")
    elif fmt == RGBA32:
        return Image.frombytes("RGBA", (w, h), data[:w * h * 4])
    elif fmt == ARGB32:
        return Image.frombytes("RGBA", (w, h), data[:w * h * 4], "raw", "ARGB")
    elif fmt == ALPHA8:
        a = Image.frombytes("L", (w, h), data[:w * h])
        img = Image.new("RGBA", (w, h), (255, 255, 255, 255))
        img.putalpha(a)
        return img
    else:
        raise ValueError("cannot decode format %s" % NAMES.get(fmt, fmt))
    return Image.frombytes("RGBA", (w, h), b, "raw", "BGRA")


def unity_rows_to_image(img):
    """Unity keeps rows bottom up, a PNG top down"""
    from PIL import Image
    return img.transpose(Image.FLIP_TOP_BOTTOM)


def encode(img, fmt):
    import etcpak
    from PIL import Image
    rgba = img.convert("RGBA").tobytes()
    w, h = img.size
    if fmt == RGBA32:
        return rgba
    if w % 4 or h % 4:          # whole blocks: pad the small mips
        pw, ph = max(4, (w + 3) // 4 * 4), max(4, (h + 3) // 4 * 4)
        pad = Image.new("RGBA", (pw, ph))
        pad.paste(img.convert("RGBA"), (0, 0))
        rgba = pad.tobytes()
        w, h = pw, ph
    if fmt == DXT1:
        return etcpak.compress_bc1(rgba, w, h)
    if fmt == DXT5:
        return etcpak.compress_bc3(rgba, w, h)
    if fmt == BC7:
        return etcpak.compress_bc7(rgba, w, h, None)
    raise ValueError("cannot encode format %s" % NAMES.get(fmt, fmt))


def build_chain(img, fmt, mips=None):
    """an image (rows in Unity's order) and its box-filtered mips, encoded: (data, mips)"""
    from PIL import Image
    w, h = img.size
    mips = mips or full_mips(w, h)
    out = []
    cur = img.convert("RGBA")
    for i in range(mips):
        lw, lh = max(1, w >> i), max(1, h >> i)
        if cur.size != (lw, lh):
            cur = cur.resize((lw, lh), Image.BOX)
        out.append(encode(cur, fmt)[:level_size(fmt, lw, lh)])
    return b"".join(out), mips


def unpack_crunch(data, expected):
    """a crunched texture's top level, unpacked in a child process (a native fault there cannot end the converter),
    tried up to four times. Unity 5.6 writes the original crunch format."""
    worker = os.path.join(os.path.dirname(os.path.abspath(__file__)), "crunch_worker.py")
    last = None
    for _ in range(4):
        r = subprocess.run([sys.executable, "-I", "-B", worker], input=data, capture_output=True)
        if r.returncode == 0 and len(r.stdout) >= expected:
            return r.stdout
        last = f"exit {r.returncode}, {len(r.stdout)} bytes, {r.stderr[-300:].decode('utf-8', 'replace')}"
    raise RuntimeError("unpacking a crunched texture failed four times: " + last)


def convert_texture2d(tex):
    """(Unity format, width, height, mips, data) ready for LoadRawTextureData"""
    from PIL import Image
    fmt = int(tex.m_TextureFormat)
    w, h, mips = tex.m_Width, tex.m_Height, max(1, tex.m_MipCount)
    if fmt in (DXT1C, DXT5C):
        data = raw_data(tex)
        base = DXT1 if fmt == DXT1C else DXT5
        lvl0 = unpack_crunch(data, level_size(base, w, h))
        img = decode_level(base, lvl0, w, h)
        rest = build_chain(img.resize((max(1, w >> 1), max(1, h >> 1)), Image.BOX), base, mips - 1)[0] if mips > 1 else b""
        return base, w, h, mips, lvl0[:level_size(base, w, h)] + rest
    if fmt in BLOCK or fmt in PIXEL:
        data = raw_data(tex)
        need = chain_size(fmt, w, h, mips)
        if len(data) < need:
            raise ValueError(f"{tex.m_Name}: {len(data)} bytes, its size needs {need}")
        if fmt == ARGB32:           # the game's loader takes RGBA32
            b = bytearray(data[:need])
            for i in range(0, len(b), 4):
                a, r, g, bb = b[i:i + 4]
                b[i:i + 4] = bytes((r, g, bb, a))
            return RGBA32, w, h, mips, bytes(b)
        return fmt, w, h, mips, data[:need]
    # any other format UnityPy decodes (RGB565, RGBA4444, ...): RGBA32 with a full chain
    img = unity_rows_to_image(tex.image.convert("RGBA"))
    data, n = build_chain(img, RGBA32, full_mips(w, h) if mips > 1 else 1)
    return RGBA32, w, h, n, data


def level0_image(tex):
    """the top level as an RGBA PIL image, rows in Unity's order (for conversions)"""
    fmt = int(tex.m_TextureFormat)
    w, h = tex.m_Width, tex.m_Height
    if fmt in (DXT1C, DXT5C):
        fmt = DXT1 if fmt == DXT1C else DXT5
        return decode_level(fmt, unpack_crunch(raw_data(tex), level_size(fmt, w, h)), w, h)
    if fmt in BLOCK and fmt != BC6H or fmt in PIXEL:
        return decode_level(fmt, raw_data(tex), w, h)
    return unity_rows_to_image(tex.image.convert("RGBA"))


def dxt5_opaque(data):
    """every DXT5 block's alpha set to 255 (alpha endpoints 255 and 255, indices 0), the color half untouched"""
    b = bytearray(data)
    for i in range(0, len(b) - 15, 16):
        b[i:i + 8] = b"\xff\xff\x00\x00\x00\x00\x00\x00"
    return bytes(b)


def pack_f45t(fmt, w, h, mips, data, linear):
    return struct.pack("<4sHHIIIII", b"F45T", 1, 1 if linear else 0, w, h, fmt, mips, len(data)) + data


def read_f45t(buf):
    if len(buf) < HEADER_T:
        raise ValueError("not a texture file: too short")
    magic, ver, flags, w, h, fmt, mips, n = struct.unpack_from("<4sHHIIIII", buf, 0)
    if magic != b"F45T":
        raise ValueError("not a texture file")
    if HEADER_T + n > len(buf):
        raise ValueError("the texture file is cut short")
    return dict(version=ver, linear=bool(flags & 1), width=w, height=h, format=fmt, mips=mips, data=buf[HEADER_T:HEADER_T + n])


def check_f45t(buf):
    """problems of a texture file ([] when none)"""
    try:
        h = read_f45t(buf)
    except ValueError as e:
        return [str(e)]
    out = []
    if h["version"] != 1:
        out.append(f"texture file version {h['version']} is not 1")
    if h["format"] not in LOADABLE:
        out.append(f"format {NAMES.get(h['format'], h['format'])} is not one the game loads")
        return out
    if h["width"] < 1 or h["height"] < 1 or h["mips"] < 1:
        out.append("its size or mip count is zero")
        return out
    if h["mips"] > full_mips(h["width"], h["height"]):
        out.append(f"{h['mips']} mips is more than a full chain")
    need = chain_size(h["format"], h["width"], h["height"], h["mips"])
    if len(h["data"]) != need:
        out.append(f"{len(h['data'])} data bytes, {h['width']}x{h['height']} with {h['mips']} mips needs {need}")
    return out


def pack_f45c(fmt, size, mips, faces, linear):
    per = len(faces[0])
    if len(faces) != 6 or any(len(f) != per for f in faces):
        raise ValueError("a cubemap needs six faces of the same size")
    return struct.pack("<4sHHIIII", b"F45C", 1, 1 if linear else 0, size, fmt, mips, per) + b"".join(faces)


def read_f45c(buf):
    if len(buf) < HEADER_C:
        raise ValueError("not a cubemap file: too short")
    magic, ver, flags, size, fmt, mips, per = struct.unpack_from("<4sHHIIII", buf, 0)
    if magic != b"F45C":
        raise ValueError("not a cubemap file")
    if HEADER_C + 6 * per > len(buf):
        raise ValueError("the cubemap file is cut short")
    return dict(version=ver, linear=bool(flags & 1), size=size, format=fmt, mips=mips, face_bytes=per,
                faces=[buf[HEADER_C + i * per:HEADER_C + (i + 1) * per] for i in range(6)])


def check_f45c(buf):
    try:
        c = read_f45c(buf)
    except ValueError as e:
        return [str(e)]
    if c["format"] not in LOADABLE:
        return [f"format {NAMES.get(c['format'], c['format'])} is not one the game loads"]
    need = chain_size(c["format"], c["size"], c["size"], c["mips"])
    return [] if c["face_bytes"] == need else [f"{c['face_bytes']} bytes per face, {need} expected"]


def cubemap_faces(cube):
    """a Unity Cubemap's six face chains (Unity keeps face after face, each with all its mips)"""
    data = raw_data(cube)
    fmt = int(cube.m_TextureFormat)
    size, mips = cube.m_Width, max(1, cube.m_MipCount)
    per = chain_size(fmt, size, size, mips)
    if len(data) < per * 6:
        raise ValueError(f"{cube.m_Name}: {len(data)} bytes, six faces need {per * 6}")
    return fmt, size, mips, [data[i * per:(i + 1) * per] for i in range(6)]


def png_bytes(img):
    """a PIL image as PNG bytes (pictures and icons, rows top down)"""
    import io
    b = io.BytesIO()
    img.save(b, "PNG", optimize=True)
    return b.getvalue()
