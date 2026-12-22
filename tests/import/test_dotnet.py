"""The C# readers of the converted formats (src\\Import\\Backend\\ImportFiles.cs, compiled alone on .NET) on files
the Python converter wrote: texture and cubemap headers, mesh section offsets, safe paths, and the origin marker.
Needs TUBEKIT_RETUBED (its compiler and .NET). Skipped without it."""
import os
import sys
import subprocess
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _support  # noqa: E402
from PIL import Image  # noqa: E402

from tubekit_py import cache as C, origin as O  # noqa: E402
from tubekit_py.unity import meshes as MS  # noqa: E402
from tubekit_py.unity import textures as T  # noqa: E402
from test_formats import quad  # noqa: E402


@unittest.skipUnless(_support.retubed(), "set TUBEKIT_RETUBED to a RETUBED folder to run the .NET readers")
class DotnetReadersTest(unittest.TestCase):
    def test_readers_agree_with_the_writers(self):
        d = _support.tmpdir(self)
        out = C.OutputFolder(d)
        cases, want = [], []
        # textures of every format the converter writes, and broken ones
        img = Image.new("RGBA", (64, 32), (10, 20, 30, 255))
        for fmt, linear in ((T.DXT1, False), (T.DXT5, True), (T.BC7, False), (T.RGBA32, True)):
            data, mips = T.build_chain(img, fmt)
            name = f"t{fmt}.f45t"
            out.write_bytes(name, T.pack_f45t(fmt, 64, 32, mips, data, linear))
            cases.append(f"tex {name}")
            want.append(f"ok {name} 64x32 {fmt} {mips} {linear} {len(data)} 28")
        out.write_bytes("bc4.f45t", T.pack_f45t(T.BC4, 8, 8, 1, b"\0" * 32, True))
        cases.append("tex bc4.f45t")
        want.append("ok bc4.f45t 8x8 26 1 True 32 28")
        out.write_bytes("short.f45t", T.pack_f45t(T.DXT1, 8, 8, 1, b"\0" * 32, False)[:-4])
        cases.append("tex short.f45t")
        want.append("bad short.f45t The file is cut short.")
        out.write_bytes("crunch.f45t", T.pack_f45t(T.DXT1C, 8, 8, 1, b"\0" * 32, False))
        cases.append("tex crunch.f45t")
        want.append("bad crunch.f45t Its format 28 is not a format the converter writes.")
        out.write_bytes("wronglen.f45t", T.pack_f45t(T.DXT1, 8, 8, 1, b"\0" * 40, False))
        cases.append("tex wronglen.f45t")
        want.append("bad wronglen.f45t Its data is 40 bytes, and 8 x 8 DXT1 with 1 mips needs 32.")
        # a cubemap
        per = T.chain_size(T.DXT5, 16, 16, 5)
        out.write_bytes("sky.f45c", T.pack_f45c(T.DXT5, 16, 5, [b"\0" * per] * 6, False))
        cases.append("cube sky.f45c")
        want.append(f"ok sky.f45c 16 12 5 {per}")
        # meshes: every section, and broken layouts
        md = quad(colors=True, uv1=True)
        flags, blob, ranges, _ = MS.pack(md, keep_uv1=True, keep_colors=True)
        out.write_bytes("m.bin", blob)
        off, need = MS.section_offsets(4, flags, 6)
        sub = ";".join(f"{a},{b}" for a, b in ranges)
        cases.append(f"mesh m.bin 4 6 {flags} {sub}")
        want.append(f"ok m.bin {off['nrm']} {off['tan']} {off['uv0']} {off['uv1']} {off['col']} {off['idx']} {need - 0}")
        bad = quad()
        bad.subs = [[0, 1, 4]]
        bflags, bblob, branges, _ = MS.pack(bad)
        out.write_bytes("bad.bin", bblob)
        cases.append(f"mesh bad.bin 4 3 {bflags} 0,3")
        want.append("bad bad.bin Index 2 is 4, not below its 4 vertices.")
        cases.append(f"mesh m.bin 4 6 {flags | 128} {sub}")
        want.append("bad m.bin It is a skinned mesh, which this TubeKit does not read.")
        cases.append(f"mesh m.bin 4 6 {flags} 0,4;4,2")
        want.append("bad m.bin A submesh is outside its indices or is not whole triangles.")
        for v, fl, ni in ((100, 7, 300), (70000, 16 | 1, 3), (5, 0, 3)):
            o, n = MS.section_offsets(v, fl, ni)
            cases.append(f"sections {v} {fl} {ni}")
            want.append(f"ok sections {o.get('nrm', -1)} {o.get('tan', -1)} {o.get('uv0', -1)} {o.get('uv1', -1)} "
                        f"{o.get('col', -1)} {o['idx']} {n - (n - (o['idx'] + ni * (4 if fl & 16 else 2)))}")
        # paths and the origin marker
        cases += ["path tex/a.f45t", "path ../x.f45t", "path C:/x.f45t", "read t10.f45t", "read nothing.f45t"]
        want += ["ok path tex/a.f45t", "bad path The name ../x.f45t leaves its folder.",
                 "bad path The name C:/x.f45t leaves its folder.",
                 f"ok read {os.path.getsize(os.path.join(d, 't10.f45t'))}", "bad read The file nothing.f45t is missing."]
        pk = C.OutputFolder(os.path.join(d, "pkg"))
        O.write(pk, [{"id": "g", "kind": "h3vr", "own": False, "what": "H3VR"}])
        mine = C.OutputFolder(os.path.join(d, "mine"))
        O.write(mine, [{"id": "m", "kind": "mod", "own": True, "what": "a mod"}])
        os.makedirs(os.path.join(d, "none"))
        cases += ["origin pkg", "origin mine", "origin none"]
        want += ["ok origin True False True", "ok origin True True True", "ok origin False True False"]
        with open(os.path.join(d, "cases.txt"), "w") as f:
            f.write("\n".join(cases) + "\n")
        dotnet, dll, env = _support.compile_cs(os.path.join(_support.HERE, "ImportFilesTest.cs"),
                                               [os.path.join("Import", "Backend", "ImportFiles.cs")],
                                               os.path.join(d, "bin"))
        r = subprocess.run([dotnet, dll, d], capture_output=True, text=True, env=env)
        self.assertEqual(r.returncode, 0, r.stderr)
        got = r.stdout.strip().splitlines()
        self.assertEqual(len(got), len(want), r.stdout)
        for g, w in zip(got, want):
            self.assertEqual(g, w)


if __name__ == "__main__":
    unittest.main()
