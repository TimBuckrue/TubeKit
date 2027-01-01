"""The converted formats on made-up data: mesh blobs, texture and cubemap files, packed-map conversions, the mesh
store, the manifest, and the generic check of a folder."""
import json
import os
import struct
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _support  # noqa: E402
from PIL import Image  # noqa: E402

from tubekit_py import cache as C  # noqa: E402
from tubekit_py import materials as M  # noqa: E402
from tubekit_py.unity import meshes as MS  # noqa: E402
from tubekit_py.unity import textures as T  # noqa: E402


def quad(name="Quad", n=1, colors=False, uv1=False):
    md = MS.MeshData()
    md.name = name
    md.pos = [(0, 0, 0), (1, 0, 0), (1, 1, 0), (0, 1, 0)] * n
    md.nrm = [(0, 0, -1)] * 4 * n
    md.tan = [(1, 0, 0, -1)] * 4 * n
    md.uv0 = [(0, 0), (1, 0), (1, 1), (0, 1)] * n
    if uv1:
        md.uv1 = [(0.5, 0.5)] * 4 * n
    if colors:
        md.col = [(1, 0.5, 0, 1)] * 4 * n
    md.subs = [[0, 1, 2], [0, 2, 3]]
    return md


class MeshBlobTest(unittest.TestCase):
    def test_round_trip_every_section(self):
        md = quad(colors=True, uv1=True)
        flags, blob, ranges, b = MS.pack(md, keep_uv1=True, keep_colors=True)
        self.assertEqual(flags, MS.F_NORMALS | MS.F_TANGENTS | MS.F_UV0 | MS.F_UV1 | MS.F_COLOR)
        self.assertEqual(ranges, [[0, 3], [3, 3]])
        self.assertEqual(b, [0, 0, 0, 1, 1, 0])
        self.assertEqual(len(blob) % 4, 0)
        off, need = MS.section_offsets(4, flags, 6)
        self.assertEqual(need, len(blob))
        self.assertEqual(off, {"pos": 0, "nrm": 48, "tan": 64, "uv0": 80, "uv1": 112, "col": 144, "idx": 160})
        u = MS.unpack(blob, 4, flags, 6)
        self.assertEqual(u["idx"], [0, 1, 2, 0, 2, 3])
        self.assertEqual([tuple(p) for p in u["pos"]], md.pos)
        self.assertAlmostEqual(u["nrm"][0][2], -1.0)
        self.assertEqual(u["tan"][0][3], -1.0)
        self.assertEqual(tuple(u["uv1"][0]), (0.5, 0.5))
        self.assertAlmostEqual(u["col"][0][1], 128 / 255.0, places=3)
        self.assertEqual(MS.check_blob(blob, 4, flags, 6, ranges, b), [])

    def test_32_bit_indices_above_65535_vertices(self):
        md = MS.MeshData()
        md.pos = [(float(i), 0.0, 0.0) for i in range(70000)]
        md.subs = [[0, 69998, 69999]]
        flags, blob, ranges, _ = MS.pack(md)
        self.assertTrue(flags & MS.F_IDX32)
        self.assertEqual(MS.unpack(blob, 70000, flags, 3)["idx"], [0, 69998, 69999])

    def test_odd_index_count_is_padded(self):
        md = quad()
        md.subs = [[0, 1, 2]]
        _, blob, _, _ = MS.pack(md, keep_normals=False, keep_tangents=False, keep_uv=False)
        self.assertEqual(len(blob), 48 + 8)

    def test_check_finds_mistakes(self):
        flags, blob, ranges, b = MS.pack(quad())
        self.assertTrue(MS.check_blob(blob, 3, flags, 6, ranges, b))                   # index 3 not below 3 vertices
        self.assertTrue(MS.check_blob(blob, 4, flags, 6, [[0, 4], [4, 2]], b))         # not whole triangles
        self.assertTrue(MS.check_blob(blob, 4, flags | MS.F_SKIN, 6, ranges, b))       # reserved flag
        self.assertTrue(MS.check_blob(blob[:20], 4, flags, 6, ranges, b))              # cut short
        self.assertTrue(MS.check_blob(blob, 4, flags, 6, ranges, [0, 0, 0, 2, 2, 2]))  # bounds differ

    def test_transform_mirrors_winding(self):
        md = quad()
        MS.transform(md, [-1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1])
        self.assertEqual(md.subs[0], [0, 2, 1])
        self.assertEqual(md.tan[0][3], 1.0)

    def test_box(self):
        md = MS.box((0, 1, 0), (2, 2, 2))
        self.assertEqual(md.vcount, 8)
        self.assertEqual(md.tris, 12)
        self.assertEqual(MS.bounds(md.pos), [-1, 0, -1, 1, 2, 1])

    def test_fix_normals(self):
        md = quad()
        md.nrm = None
        MS.fix_normals(md)
        self.assertAlmostEqual(md.nrm[0][2], 1.0)


class TextureFileTest(unittest.TestCase):
    def img(self, w=64, h=32, alpha=255):
        im = Image.new("RGBA", (w, h), (200, 100, 50, alpha))
        for x in range(w):
            im.putpixel((x, 0), (x * 4 % 256, 0, 255, alpha))
        return im

    def test_chain_and_file_for_each_written_format(self):
        for fmt in (T.DXT1, T.DXT5, T.BC7, T.RGBA32):
            data, mips = T.build_chain(self.img(), fmt)
            self.assertEqual(mips, 7)
            self.assertEqual(len(data), T.chain_size(fmt, 64, 32, 7))
            buf = T.pack_f45t(fmt, 64, 32, mips, data, fmt == T.RGBA32)
            self.assertEqual(buf[:4], b"F45T")
            self.assertEqual(len(buf), 28 + len(data))
            self.assertEqual(T.check_f45t(buf), [])
            h = T.read_f45t(buf)
            self.assertEqual((h["width"], h["height"], h["format"], h["mips"], h["linear"]), (64, 32, fmt, 7, fmt == T.RGBA32))

    def test_header_layout_is_fixed(self):
        buf = T.pack_f45t(T.DXT1, 4, 4, 1, b"\0" * 8, True)
        self.assertEqual(struct.unpack("<4sHHIIIII", buf[:28]), (b"F45T", 1, 1, 4, 4, 10, 1, 8))

    def test_check_finds_mistakes(self):
        good = T.pack_f45t(T.DXT1, 8, 8, 2, b"\0" * 40, False)
        self.assertEqual(T.check_f45t(good), [])
        self.assertTrue(T.check_f45t(b"NOPE" + good[4:]))
        self.assertTrue(T.check_f45t(good[:-1]))
        self.assertTrue(T.check_f45t(T.pack_f45t(T.DXT1, 8, 8, 5, b"\0" * 40, False)))        # more mips than a chain
        self.assertTrue(T.check_f45t(T.pack_f45t(T.DXT1, 8, 8, 2, b"\0" * 48, False)))        # wrong length
        self.assertTrue(T.check_f45t(T.pack_f45t(29, 8, 8, 1, b"\0" * 32, False)))           # crunched: not loadable

    def test_decode_back(self):
        data, _ = T.build_chain(self.img(16, 16), T.DXT1, 1)
        im = T.decode_level(T.DXT1, data, 16, 16)
        r, g, b, a = im.getpixel((8, 8))
        self.assertLess(abs(r - 200) + abs(g - 100) + abs(b - 50), 30)

    def test_dxt5_opaque(self):
        data, _ = T.build_chain(self.img(8, 8, alpha=10), T.DXT5, 1)
        im = T.decode_level(T.DXT5, T.dxt5_opaque(data), 8, 8)
        self.assertEqual(im.getpixel((3, 3))[3], 255)

    def test_cubemap_file(self):
        per = T.chain_size(T.DXT1, 8, 8, 4)
        faces = [bytes([i]) * per for i in range(6)]
        buf = T.pack_f45c(T.DXT1, 8, 4, faces, False)
        self.assertEqual(T.check_f45c(buf), [])
        c = T.read_f45c(buf)
        self.assertEqual(c["faces"][5][:1], b"\x05")
        self.assertTrue(T.check_f45c(buf[:-1]))
        with self.assertRaises(ValueError):
            T.pack_f45c(T.DXT1, 8, 4, faces[:5], False)

    def test_png_bytes(self):
        self.assertEqual(T.png_bytes(self.img(4, 4))[:8], b"\x89PNG\r\n\x1a\n")


class PackedMapTest(unittest.TestCase):
    def test_conversions_to_orm(self):
        src = Image.new("RGBA", (4, 4), (10, 20, 30, 40))          # R, G, B, A of the source map
        self.assertEqual(M.convert_packed(src, "alloy_spec").getpixel((0, 0)), (20, 40, 10))
        self.assertEqual(M.convert_packed(src, "alloy_spec+nometal").getpixel((0, 0)), (20, 40, 0))
        # Alloy's sliders: occlusion at half strength, roughness times 0.5, metal times 0.2
        self.assertEqual(M.convert_packed(src, "alloy_spec+x500_500_200").getpixel((0, 0)), (138, 20, 2))
        self.assertEqual(M.convert_packed(src, "nm_bark").getpixel((0, 0)), (20, 215, 10))
        self.assertEqual(M.convert_packed(src, "nm_leaves").getpixel((0, 0)), (20, 215, 0))
        self.assertEqual(M.convert_packed(src, "std_metallic").getpixel((0, 0)), (255, 215, 10))
        with self.assertRaises(ValueError):
            M.convert_packed(src, "nothing")


class StoreAndManifestTest(unittest.TestCase):
    def test_mesh_store_dedupes_and_aligns(self):
        d = _support.tmpdir(self)
        st = C.MeshStore()
        a = st.add(quad("A"))
        b = st.add(quad("B"))                  # the same content
        md = quad("C")
        md.subs = [[0, 1, 2]]
        c = st.add(md)
        self.assertEqual((a, b, c), (0, 0, 1))
        self.assertEqual(st.index[1]["off"] % 16, 0)
        out = C.OutputFolder(d)
        st.flush(out)
        with open(os.path.join(d, "meshes.bin"), "rb") as f:
            bin_ = f.read()
        e = st.index[1]
        self.assertEqual(MS.check_blob(bin_[e["off"]:e["off"] + e["len"]], e["v"], e["flags"], e["i"], e["sub"], e["bounds"]), [])

    def test_output_folder_refuses_escape(self):
        out = C.OutputFolder(_support.tmpdir(self))
        with self.assertRaises(ValueError):
            out.write_bytes("../x.bin", b"x")

    def test_runtime_files(self):
        self.assertTrue(C.is_runtime_file("vendo_light_x.png"))
        self.assertFalse(C.is_runtime_file("tex/vendo_x.png"))
        self.assertTrue(C.is_runtime_file("runtime/state.json"))
        self.assertFalse(C.is_runtime_file("tex/a.f45t"))

    def test_manifest_and_verify(self):
        d = _support.tmpdir(self)
        out = C.OutputFolder(d)
        out.write_bytes("tex/a.f45t", T.pack_f45t(T.DXT1, 4, 4, 1, b"\0" * 8, False))
        out.write_bytes("vendo_icon.png", b"\x89PNG\r\n\x1a\nxx")        # a run-time file: left out
        out.write_json("report.json", {})
        m = C.write_manifest(d, 3, "1.2.0", source={"what": "test"})
        self.assertEqual(list(m["files"]), ["tex/a.f45t"])
        self.assertEqual((m["format"], m["extractor"], m["complete"]), (3, "1.2.0", True))
        self.assertEqual(C.verify(d, log=lambda *_: None), [])
        p, _ = C.check_manifest(d, fmt=3, min_producer="1.2")
        self.assertEqual(p, [])
        p, _ = C.check_manifest(d, fmt=4, min_producer="1.3")
        self.assertEqual(len(p), 2)
        with open(os.path.join(d, "tex", "a.f45t"), "r+b") as f:
            f.seek(30)
            f.write(b"\x01")
        self.assertTrue(any("differs" in x for x in C.verify(d, log=lambda *_: None)))
        os.remove(os.path.join(d, "tex", "a.f45t"))
        self.assertTrue(any("missing" in x for x in C.verify(d, log=lambda *_: None)))

    def test_versions(self):
        self.assertEqual(C.compare_versions("2.11.1", "2.11.0"), 1)
        self.assertEqual(C.compare_versions("2.9", "2.11"), -1)
        self.assertEqual(C.compare_versions("1.0", "1.0.0"), 0)


if __name__ == "__main__":
    unittest.main()
