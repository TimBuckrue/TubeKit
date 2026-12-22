"""Builds the report of the game's own campaign and free play without TubeKit (CampaignsPlainReport.cs, with GameReport
from tests\\campaigns\\mod\\src\\SelfTestCampaignsGameReport.cs), a BepInEx plugin that does not reference TubeKit.

    python tests\\campaigns\\plain\\build_plain.py --retubed <RETUBED folder> [--out <folder>]

It is compiled with RETUBED's own compiler against the game's managed DLLs and BepInEx only. The output folder (default
tests\\campaigns\\plain\\build) gets TubeKitCampaignsPlain\\TubeKitCampaignsPlain.dll. tests\\campaigns\\run_control.py
builds and runs it.
"""
import argparse
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools"))
import build  # noqa: E402

SOURCES = [os.path.join(HERE, "CampaignsPlainReport.cs"),
           os.path.join(HERE, "..", "mod", "src", "SelfTestCampaignsGameReport.cs")]


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--retubed", required=True)
    ap.add_argument("--out", default=os.path.join(HERE, "build"))
    a = ap.parse_args(argv)
    r = a.retubed
    game, bep = os.path.join(r, "recompdata", "game"), os.path.join(r, "recompdata", "mods", "BepInEx")
    refs = [x for x in build.references(game, bep) if os.path.basename(x).lower() != "tubekit.dll"]
    out_dir = os.path.join(os.path.abspath(a.out), "TubeKitCampaignsPlain")
    dll = os.path.join(out_dir, "TubeKitCampaignsPlain.dll")
    ok, errs, warns, text = build.compile_dll(refs, [os.path.normpath(s) for s in SOURCES], dll,
                                              build.find_csc(os.path.join(r, "app", "tools", "roslyn")),
                                              os.path.join(r, "app", "dotnet", "dotnet.exe"))
    for w in warns:
        print(w)
    if not ok:
        print("\n".join(errs[:60]) or text)
        print("TubeKitCampaignsPlain: compile failed")
        return 1
    for f in os.listdir(out_dir):
        if f.endswith((".rsp", ".xml")):
            os.remove(os.path.join(out_dir, f))
    print(f"TubeKitCampaignsPlain: {dll} ({len(warns)} warnings)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
