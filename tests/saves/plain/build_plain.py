"""Builds the check of saves without TubeKit (SavesPlainCheck.cs), a BepInEx plugin that does not reference TubeKit.

    python tests\\saves\\plain\\build_plain.py --retubed <RETUBED folder> [--out <folder>]

It is compiled with RETUBED's own compiler against the game's managed DLLs and BepInEx only. The output folder (default
tests\\saves\\plain\\build) gets TubeKitSavesPlain\\TubeKitSavesPlain.dll. Run it with
"tubekit.py test --without-tubekit --mod <that DLL> --suite tubekit.test.saves.plain:plain --saves <a run's userdata>",
or let tests\\saves\\run_pair.py do both runs.
"""
import argparse
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools"))
import build  # noqa: E402


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--retubed", required=True)
    ap.add_argument("--out", default=os.path.join(HERE, "build"))
    a = ap.parse_args(argv)
    r = a.retubed
    game, bep = os.path.join(r, "recompdata", "game"), os.path.join(r, "recompdata", "mods", "BepInEx")
    refs = [x for x in build.references(game, bep) if os.path.basename(x).lower() != "tubekit.dll"]
    out_dir = os.path.join(os.path.abspath(a.out), "TubeKitSavesPlain")
    dll = os.path.join(out_dir, "TubeKitSavesPlain.dll")
    ok, errs, warns, text = build.compile_dll(refs, [os.path.join(HERE, "SavesPlainCheck.cs"), os.path.join(HERE, "DesktopHands.cs")], dll,
                                              build.find_csc(os.path.join(r, "app", "tools", "roslyn")),
                                              os.path.join(r, "app", "dotnet", "dotnet.exe"))
    for w in warns:
        print(w)
    if not ok:
        print("\n".join(errs[:60]) or text)
        print("TubeKitSavesPlain: compile failed")
        return 1
    for f in os.listdir(out_dir):
        if f.endswith((".rsp", ".xml")):
            os.remove(os.path.join(out_dir, f))
    print(f"TubeKitSavesPlain: {dll} ({len(warns)} warnings)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
