"""Build TubeKit and the Vendo test mod, and install both into a RETUBED folder for a desktop self-test.

    python tests\\vendo\\build_mod.py --retubed C:\\RETUBED [--out <dir>] [--install]

It compiles TubeKit (src\\**\\*.cs) into <out>\\TubeKit\\TubeKit.dll and the *.cs files of tests\\vendo\\mod into
<out>\\TubeKitVendoTest\\TubeKitVendoTest.dll, against the game's managed assemblies, BepInEx, and that TubeKit.dll, and
copies every other file of tests\\vendo\\mod beside it, as TubeKit's test runner does: the supplied picture
test_picture_3x1.png (1536 x 512, true to 3:1) and the main page button's picture test_button_4x1.png (1024 x 256).
--picture writes both pictures again. The default <out> is
build\\vendo_test. TubeKit must compile with no errors (its warnings are shown), and the test mod with no errors and no
warnings.

--install copies them into <RETUBED>\\recompdata\\mods\\BepInEx\\plugins\\H3VR2-TubeKit and
...\\plugins\\TubeKitVendoTest, replacing what is there. Then it prints the command that starts the suite:

    C:\\RETUBED\\RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.vendo:vendo -tubekit-selftest-out <folder>

Results: <folder>\\tubekit.test.vendo.vendo.selftest.json and .txt, and the drawn pictures. Run it twice: the second run
also proves that a drawn picture is loaded from the cache. Remove the plugin folder TubeKitVendoTest afterwards (or on
RETUBED's Mods page): its test items are listed in the VendO while it is installed.
"""
import argparse
import glob
import os
import shutil
import struct
import sys
import zlib

HERE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "mod")
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools"))
import build  # noqa: E402

MOD = "TubeKitVendoTest"
GUID = "tubekit.test.vendo"
PICTURE = "test_picture_3x1.png"
BUTTON_PICTURE = "test_button_4x1.png"


def png(path, w, h, pixel):
    """an RGB PNG; pixel(x, y) gives (r, g, b), y from the top"""
    rows = bytearray()
    for y in range(h):
        rows.append(0)
        for x in range(w):
            rows.extend(pixel(x, y))

    def chunk(kind, data):
        c = struct.pack(">I", len(data)) + kind + data
        return c + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0)) +
                chunk(b"IDAT", zlib.compress(bytes(rows), 9)) + chunk(b"IEND", b""))


def picture(path):
    """the VendO's gray ground with a 300 x 300 square and a ring: drawn true to 3:1, so the square shows square"""
    def px(x, y):
        if 618 <= x < 918 and 106 <= y < 406:
            return (190, 120, 60)
        d = ((x - 300) ** 2 + (y - 256) ** 2) ** 0.5
        if 120 <= d < 150:
            return (60, 60, 60)
        return (134, 134, 132)
    png(path, 1536, 512, px)


def button_picture(path):
    """a main page button's picture, 1024 x 256 as the game's are: three orange blocks on dark blue, easy to tell apart"""
    def px(x, y):
        if 40 <= y < 216 and any(a <= x < a + 240 for a in (72, 392, 712)):
            return (230, 130, 40)
        return (30, 40, 90)
    png(path, 1024, 256, px)


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--retubed", required=True, help="a RETUBED folder that has been set up once, with mods turned on")
    ap.add_argument("--out", help="default: build\\vendo_test")
    ap.add_argument("--install", action="store_true", help="copy both into the RETUBED folder's BepInEx plugins")
    ap.add_argument("--picture", action="store_true", help="write tests\\vendo\\mod\\" + PICTURE + " and " + BUTTON_PICTURE + " again")
    a = ap.parse_args(argv)
    if a.picture or not os.path.isfile(os.path.join(HERE, PICTURE)):
        picture(os.path.join(HERE, PICTURE))
    if a.picture or not os.path.isfile(os.path.join(HERE, BUTTON_PICTURE)):
        button_picture(os.path.join(HERE, BUTTON_PICTURE))
    r = os.path.abspath(a.retubed)
    game = os.path.join(r, "recompdata", "game")
    bepinex = os.path.join(r, "recompdata", "mods", "BepInEx")
    csc = build.find_csc(os.path.join(r, "app", "tools", "roslyn"))
    dotnet = os.path.join(r, "app", "dotnet", "dotnet.exe")
    out = os.path.abspath(a.out or os.path.join(ROOT, "build", "vendo_test"))
    refs = build.references(game, bepinex)

    kit = os.path.join(out, "TubeKit", "TubeKit.dll")
    ok, errs, warns, text = build.compile_dll(refs, build.sources(), kit, csc, dotnet, doc=os.path.splitext(kit)[0] + ".xml")
    for ln in warns:
        print(ln)
    if not ok:
        print("\n".join(errs[:60]) or text)
        print(f"TubeKit: compile failed ({len(errs)} errors, {len(warns)} warnings)")
        return 1
    print(f"TubeKit: {kit} ({len(warns)} warnings)")

    dll = os.path.join(out, MOD, MOD + ".dll")
    srcs = sorted(glob.glob(os.path.join(HERE, "*.cs")))
    ok, errs, warns, text = build.compile_dll(refs + [kit], srcs, dll, csc, dotnet, extra=["-nowarn:CS1591"])
    for ln in warns:
        print(ln)
    if not ok or warns:
        print("\n".join(errs[:60]) or text)
        print(f"{MOD}: compile failed ({len(errs)} errors, {len(warns)} warnings)")
        return 1
    others = []
    for f in sorted(os.listdir(HERE)):
        src = os.path.join(HERE, f)
        if os.path.isfile(src) and not f.endswith(".cs"):
            shutil.copy2(src, os.path.join(out, MOD, f))
            others.append(os.path.join(out, MOD, f))
    print(f"{MOD}: {dll}, and beside it: {', '.join(os.path.basename(o) for o in others) or 'nothing'}")

    if a.install:
        plugins = os.path.join(bepinex, "plugins")
        for files, folder in (([kit], "H3VR2-TubeKit"), ([dll] + others, MOD)):
            dest = os.path.join(plugins, folder)
            os.makedirs(dest, exist_ok=True)
            for src in files:
                shutil.copy2(src, os.path.join(dest, os.path.basename(src)))
                print(f"installed {os.path.basename(src)} in {dest}")
        results = os.path.join(bepinex, "selftest")
        exe = os.path.join(r, "RETUBED.exe")
        print("\nStart the suite with:")
        print(f'  "{exe}" --play --desktop -- -tubekit-selftest {GUID}:vendo -tubekit-selftest-out "{results}"')
        print(f"Results: {results}\\{GUID}.vendo.selftest.json")
    return 0


if __name__ == "__main__":
    sys.exit(main())
