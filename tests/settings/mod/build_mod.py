"""Builds TubeKit's Settings test mod (TubeKitSettingsTest.dll), and with --install puts it and TubeKit into a RETUBED.

    python tests\\settings\\mod\\build_mod.py --retubed C:\\RETUBED [--out <dir>] [--tubekit <TubeKit.dll>] [--install]

--retubed, or --game, --bepinex, --roslyn, and --dotnet, name the tools and references as for tools\\build.py.
--tubekit uses a TubeKit.dll that is already built. Without it, TubeKit is built first into the same output folder.
--out is the output folder (default: build\\settings_test).
--install copies TubeKit.dll to <RETUBED>\\recompdata\\mods\\BepInEx\\plugins\\H3VR2-TubeKit and the test mod to
<RETUBED>\\recompdata\\mods\\BepInEx\\plugins\\TubeKitSettingsTest. Mods must be turned on in RETUBED.

Then run the suite (the game starts on the desktop, runs it, writes the results, and quits):
    C:\\RETUBED\\RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.settings:settings -tubekit-selftest-out C:\\RETUBED\\selftest
The results are tubekit.test.settings.settings.selftest.json and .txt in that folder, and the lines in BepInEx's
LogOutput.log under "TubeKit Settings Test".
"""
import argparse
import os
import shutil
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools"))
import build  # noqa: E402

NAME = "TubeKitSettingsTest"


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    for opt in ("--retubed", "--game", "--bepinex", "--roslyn", "--dotnet", "--tubekit"):
        ap.add_argument(opt)
    ap.add_argument("--out", help="default: build\\settings_test")
    ap.add_argument("--install", action="store_true", help="copy TubeKit and the test mod into the RETUBED named by --retubed")
    a = build.resolve(ap.parse_args(argv))
    out_dir = os.path.abspath(a.out or os.path.join(ROOT, "build", "settings_test"))
    csc = build.find_csc(a.roslyn)

    tubekit = os.path.abspath(a.tubekit) if a.tubekit else None
    if tubekit is None:
        tubekit = os.path.join(out_dir, "TubeKit.dll")
        ok, errs, warns, text = build.compile_dll(build.references(a.game, a.bepinex), build.sources(), tubekit, csc, a.dotnet,
                                                  doc=os.path.join(out_dir, "TubeKit.xml"))
        if not ok:
            print("\n".join(errs[:80]) or text)
            print("TubeKit: compile failed")
            return 1
        print(f"TubeKit: {tubekit} ({len(warns)} warnings)")
    elif not os.path.isfile(tubekit):
        sys.exit(f"{tubekit}: not there")

    out = os.path.join(out_dir, NAME + ".dll")
    srcs = [os.path.join(HERE, f) for f in sorted(os.listdir(HERE)) if f.endswith(".cs")]
    ok, errs, warns, text = build.compile_dll(build.references(a.game, a.bepinex) + [tubekit], srcs, out, csc, a.dotnet)
    for ln in warns:
        print(ln)
    if not ok:
        print("\n".join(errs[:80]) or text)
        print(f"{NAME}: compile failed ({len(errs)} errors, {len(warns)} warnings)")
        return 1
    print(f"{NAME}: {out} ({os.path.getsize(out):,} bytes); {len(errs)} errors, {len(warns)} warnings")

    if a.install:
        if not a.retubed:
            sys.exit("--install needs --retubed")
        plugins = os.path.join(a.retubed, "recompdata", "mods", "BepInEx", "plugins")
        if not os.path.isdir(plugins):
            sys.exit(f"{plugins}: not there. Turn mods on in RETUBED once.")
        for src, folder in ((tubekit, "H3VR2-TubeKit"), (out, NAME)):
            dst = os.path.join(plugins, folder)
            os.makedirs(dst, exist_ok=True)
            shutil.copy2(src, dst)
            print(f"installed {os.path.basename(src)} in {dst}")
    return 1 if warns else 0


if __name__ == "__main__":
    sys.exit(main())
