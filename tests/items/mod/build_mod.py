"""Builds TubeKit's Items test mod and, with --install, puts it and TubeKit into a RETUBED's BepInEx plugins.

    python build_mod.py --retubed <RETUBED folder> --tubekit <TubeKit.dll> [--out <folder>] [--install]

The mod is ItemsTestMod.cs, SelfTestItems.cs, SelfTestStorage.cs, SelfTestAttachments.cs, and SelfTestLooks.cs, compiled with RETUBED's
own compiler against the game's managed DLLs, BepInEx, HarmonyX, and the TubeKit.dll given. Its item packages are
tests\\items\\mod\\items (make_vectors.py writes it) and tests\\items\\mod\\parts (make_parts.py writes it). The output
folder (default tests\\items\\mod\\build) gets TubeKitItemsTest\\TubeKitItemsTest.dll and its two package folders.
--install copies TubeKit.dll to <RETUBED>\\recompdata\\mods\\BepInEx\\plugins\\H3VR2-TubeKit and the test mod to
plugins\\TubeKitItemsTest. Close the game first.
"""
import argparse
import os
import shutil
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools"))
import build  # noqa: E402


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--retubed", required=True)
    ap.add_argument("--tubekit", required=True, help="the TubeKit.dll to build against and install")
    ap.add_argument("--out", default=os.path.join(HERE, "build"))
    ap.add_argument("--install", action="store_true")
    a = ap.parse_args(argv)
    r = a.retubed
    game, bep = os.path.join(r, "recompdata", "game"), os.path.join(r, "recompdata", "mods", "BepInEx")
    refs = build.references(game, bep) + [os.path.abspath(a.tubekit)]
    out_dir = os.path.join(os.path.abspath(a.out), "TubeKitItemsTest")
    dll = os.path.join(out_dir, "TubeKitItemsTest.dll")
    srcs = [os.path.join(HERE, n) for n in ("ItemsTestMod.cs", "SelfTestItems.cs", "SelfTestStorage.cs", "SelfTestAttachments.cs", "SelfTestLooks.cs")]
    ok, errs, warns, text = build.compile_dll(refs, srcs, dll, build.find_csc(os.path.join(r, "app", "tools", "roslyn")),
                                              os.path.join(r, "app", "dotnet", "dotnet.exe"))
    for w in warns:
        print(w)
    if not ok:
        print("\n".join(errs[:60]) or text)
        print("TubeKitItemsTest: compile failed")
        return 1
    for name in ("items", "parts", "looks"):
        pkg = os.path.join(out_dir, name)
        if os.path.isdir(pkg):
            shutil.rmtree(pkg)
        shutil.copytree(os.path.join(HERE, name), pkg)
    for f in os.listdir(out_dir):
        if f.endswith((".rsp", ".xml")):
            os.remove(os.path.join(out_dir, f))
    print(f"TubeKitItemsTest: {dll} ({len(warns)} warnings)")
    if a.install:
        plugins = os.path.join(bep, "plugins")
        tk = os.path.join(plugins, "H3VR2-TubeKit")
        os.makedirs(tk, exist_ok=True)
        shutil.copy2(a.tubekit, os.path.join(tk, "TubeKit.dll"))
        dst = os.path.join(plugins, "TubeKitItemsTest")
        if os.path.isdir(dst):
            shutil.rmtree(dst)
        shutil.copytree(out_dir, dst)
        print(f"installed TubeKit into {tk} and the test mod into {dst}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
