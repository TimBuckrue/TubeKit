"""Build TubeKit and the Levels test mod, and install both into a RETUBED folder for a desktop self-test.

    python tests\\levels\\mod\\build_mod.py --retubed C:\\RETUBED [--out <dir>] [--install]

It compiles TubeKit (src\\**\\*.cs) into <out>\\TubeKit\\TubeKit.dll and this folder's *.cs into
<out>\\TubeKitLevelsTest\\TubeKitLevelsTest.dll, against the game's managed assemblies, BepInEx, and that TubeKit.dll.
The default <out> is build\\levels_test. TubeKit must compile with no errors (its warnings are shown), and the test mod
with no errors and no warnings.

--install copies them into <RETUBED>\\recompdata\\mods\\BepInEx\\plugins\\H3VR2-TubeKit and
...\\plugins\\TubeKitLevelsTest, replacing what is there. Then it prints the command that starts a suite:

    C:\\RETUBED\\RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels -tubekit-selftest-out <folder>

Suites: "levels" (listing, the placeholder tile, entering and leaving twice, the slow level), "levels-fail" (a build
that throws goes back to the Hub), and "levels-package" (the level made in the editor, package\\levels.json, copied
beside the DLL: the panel, the start, the VendO, a shot at each wall, the light and the sky, and five visits),
"levels-defaults" (a level that sets nothing gets TubeKit's sky, ambient light, sound, game mode, and bullets' box), and
"levels-navigation" (enemy navigation on, off, and gone after the leave). Results: <folder>\\tubekit.test.levels.<suite>.selftest.json and .txt.
Remove the two plugin folders afterwards (or on RETUBED's Mods page): the test levels are listed in the Hub while
they are installed.
"""
import argparse
import glob
import os
import shutil
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools"))
import build  # noqa: E402

MOD = "TubeKitLevelsTest"
# Every folder of this one is copied beside the DLL. Some hold what only Unity can make, each made again by a batch
# method when the export changes:
#   lighting_gate   TubeKit.Unity.DevTests.LightingGate.Make (the BC6H gate, a sky exported with Sky on Skybox)
#   lighting_bake   TubeKit.Unity.DevTests.LightingBakeBatch.Make (a real bake, flat and directional)
#   skinned         TubeKit.Unity.DevTests.LevelFixtures.SkinnedLevel (skinned meshes in their scene pose)
#   terrain         TubeKit.Unity.DevTests.LevelFixtures.TerrainLevel (a terrain, its holes, and its surfaces)
#   trees           TubeKit.Unity.DevTests.LevelFixtures.TreesLevel (a terrain's trees)
#   tint            TubeKit.Unity.DevTests.LevelFixtures.TintLevel (a terrain with Tint From Layers)
#   terrain_bake    TubeKit.Unity.DevTests.TerrainBakeBatch.Make (a real bake of a terrain, suite levels-terrain-bake)
#   course_bake     TubeKit.Unity.DevTests.CourseBakeBatch.Make (a course baked Non-Directional)
#   showcase        TubeKit.Unity.DevTests.ShowcaseBatch.Make (the showcase level: every feature in one level, baked)
#   showcase_course TubeKit.Unity.DevTests.ShowcaseBatch.Make (the showcase's bay as a course, baked Non-Directional)
GUID = "tubekit.test.levels"


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--retubed", required=True, help="a RETUBED folder that has been set up once, with mods turned on")
    ap.add_argument("--out", help="default: build\\levels_test")
    ap.add_argument("--install", action="store_true", help="copy both into the RETUBED folder's BepInEx plugins")
    a = ap.parse_args(argv)
    r = os.path.abspath(a.retubed)
    game = os.path.join(r, "recompdata", "game")
    bepinex = os.path.join(r, "recompdata", "mods", "BepInEx")
    csc = build.find_csc(os.path.join(r, "app", "tools", "roslyn"))
    dotnet = os.path.join(r, "app", "dotnet", "dotnet.exe")
    out = os.path.abspath(a.out or os.path.join(ROOT, "build", "levels_test"))
    refs = build.references(game, bepinex)

    kit = os.path.join(out, "TubeKit", "TubeKit.dll")
    ok, errs, warns, text = build.compile_dll(refs, build.sources(), kit, csc, dotnet, doc=os.path.splitext(kit)[0] + ".xml")
    for ln in warns:
        print(ln)
    if not ok:
        print("\n".join(errs[:60]) or text)
        print(f"TubeKit: compile failed ({len(errs)} errors, {len(warns)} warnings)")
        return 1
    # TubeKit's own gate for warnings is tools\build.py --strict. Here they are shown, and the test mod still builds.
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
    print(f"{MOD}: {dll}")
    # every folder of this one goes beside the DLL, as test-kit ships a test mod's other files: the item package with
    # the level made in the editor (package, the suite levels-package), and each suite's own packages and fixtures
    folders = sorted(d for d in os.listdir(HERE) if os.path.isdir(os.path.join(HERE, d)) and d != "__pycache__")
    for name in folders:
        dest = os.path.join(out, MOD, name)
        if os.path.isdir(dest):
            shutil.rmtree(dest)
        shutil.copytree(os.path.join(HERE, name), dest, ignore=shutil.ignore_patterns("__pycache__"))
        print(f"{MOD}: {dest}")

    if a.install:
        plugins = os.path.join(bepinex, "plugins")
        for src, folder in ((kit, "H3VR2-TubeKit"), (dll, MOD)):
            dest = os.path.join(plugins, folder)
            os.makedirs(dest, exist_ok=True)
            shutil.copy2(src, os.path.join(dest, os.path.basename(src)))
            print(f"installed {os.path.basename(src)} in {dest}")
        for name in folders:
            dest = os.path.join(plugins, MOD, name)
            if os.path.isdir(dest):
                shutil.rmtree(dest)
            shutil.copytree(os.path.join(out, MOD, name), dest)
            print(f"installed {name} in {dest}")
        results = os.path.join(bepinex, "selftest")
        exe = os.path.join(r, "RETUBED.exe")
        print("\nStart a suite (levels, or levels-fail) with:")
        print(f'  "{exe}" --play --desktop -- -tubekit-selftest {GUID}:levels -tubekit-selftest-out "{results}"')
        print(f"Results: {results}\\{GUID}.levels.selftest.json")
    return 0


if __name__ == "__main__":
    sys.exit(main())
