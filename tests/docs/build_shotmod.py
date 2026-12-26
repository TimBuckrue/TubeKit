"""Build the docs shot mod (tests\\docs\\shotmod) offline: compile it, check its item package, and stage it as the test
runner would, without starting the game.

    python tests\\docs\\build_shotmod.py --retubed <RETUBED> [--tubekit <TubeKit.dll>] [--out <folder>]

It compiles every .cs file of tests\\docs\\shotmod\\src (the developer build, SelfTest*.cs included) and, with --release,
the players' build too (SelfTest*.cs left out: it proves the suites stay out of a release), with RETUBED's own
compiler against the game's managed assemblies, BepInEx, and a TubeKit.dll (default: build\\TubeKit.dll of this
repository, read only). The DLL and the item package go to <out>\\TubeKitDocsShots (default
tests\\_out\\docshots\\shotmod_build), the folder a game run would stage. No warnings are allowed. The item package is
checked by TubeKit's reference validator (python\\tubekit_py\\itempkg.py). Exit 0 when all is well.

To take the pictures, use tools\\docs\\shots.py game, which runs the suites through tubekit.py test.
"""
import argparse
import os
import shutil
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
SHOT_MOD = os.path.join(HERE, "shotmod")
sys.path.insert(0, os.path.join(ROOT, "tools"))
sys.path.insert(0, os.path.join(ROOT, "python"))

from tk import modbuild  # noqa: E402
from tk import retubed as rt  # noqa: E402
from tk.common import ToolError  # noqa: E402
from tk.project import Project  # noqa: E402


PARTS = ["RailLaser", "ReflexSight", "Scope", "Foregrip", "Riser", "DovetailRiser", "DovetailBlock"]


def check_package(folder, want=None):
    """[problem] of the item package, by TubeKit's reference validator. The items package and, in its parts folder,
    the format 6 attachments of the item pages (loaded by the docs-items suite only)"""
    from tubekit_py import itempkg
    with open(os.path.join(folder, "items.json"), encoding="utf-8") as f:
        doc = itempkg.read(f.read())
    out = []
    if doc["error"]:
        out.append(doc["error"])
    out += [f"skipped {k}: {why}" for k, why in doc["skipped"]]
    out += [f"warning: {w}" for w in doc["warnings"]]
    want = want or ["Box", "Crate", "RailCover", "RailLight", "Pistol", "Magazine", "Round",
                    "Rifle", "Shotgun", "BoltRifle", "BreakShotgun", "BlockRifle", "Revolver", "Spas"]
    if doc["items"] != want:
        out.append(f"items {doc['items']}, expected {want}")
    parts = os.path.join(folder, "parts")
    if want != PARTS and os.path.isdir(parts):
        out += ["parts: " + x for x in check_package(parts, PARTS)]
    return out


def build(retubed, tubekit, out, release=False, say=print):
    """-> the DLL's path. Raises ToolError with the compiler's errors or any warning"""
    p = Project.load(SHOT_MOD)
    p.check()
    r = rt.find(retubed, p.data)
    r.check_build_tools()
    srcs = modbuild.generate(p) + p.sources(release)
    dll = os.path.join(out, p.assembly + ".dll")
    ok, errs, warns, text = modbuild.compile_dll(r, modbuild.references(r, tubekit), srcs, dll,
                                                 defines=["RELEASE"] if release else [])
    if not ok or warns:
        raise ToolError("\n".join((errs + warns)[:60]) or text.strip())
    say(f"{p.assembly}: {'release' if release else 'developer'} build {dll} (0 errors, 0 warnings, against {tubekit})")
    return dll


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--retubed", required=True)
    ap.add_argument("--tubekit", default=os.path.join(ROOT, "build", "TubeKit.dll"))
    ap.add_argument("--out", default=os.path.join(ROOT, "tests", "_out", "docshots", "shotmod_build"))
    ap.add_argument("--release", action="store_true", help="also compile the players' build, without the suites")
    a = ap.parse_args(argv)
    tubekit = os.path.abspath(a.tubekit)
    if not os.path.isfile(tubekit):
        print(f"No TubeKit.dll at {tubekit}. Give --tubekit.")
        return 2
    problems = check_package(os.path.join(SHOT_MOD, "items"))
    for x in problems:
        print("items.json: " + x)
    stage = os.path.join(os.path.abspath(a.out), "TubeKitDocsShots")
    try:
        dll = build(a.retubed, tubekit, stage)
        if a.release:
            build(a.retubed, tubekit, os.path.join(os.path.abspath(a.out), "release"), release=True)
    except ToolError as e:
        print(str(e))
        return 1
    items = os.path.join(stage, "items")
    if os.path.isdir(items):
        shutil.rmtree(items)
    shutil.copytree(os.path.join(SHOT_MOD, "items"), items)
    print(f"staged: {os.path.dirname(dll)} (the DLL and items)")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
