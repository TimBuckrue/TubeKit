"""The game's own campaign and free play with TubeKit and the campaigns test mod, then without TubeKit, and the two
reports compared byte for byte: one command.

    python tests\\campaigns\\run_control.py --retubed <RETUBED folder> [--tubekit <TubeKit.dll>] [--out <folder>]

1. tubekit.py test --project tests\\campaigns\\mod --suite campaigns-game: the report with TubeKit and three custom
   campaigns on the panel, into <out>\\with\\game_report.json.
2. tests\\campaigns\\plain\\build_plain.py builds the same report without TubeKit (it does not reference TubeKit).
3. tubekit.py test --without-tubekit --mod <that DLL> --suite tubekit.test.campaigns.plain:game, into
   <out>\\without\\game_report.json. The plugin fails loudly when TubeKit is loaded after all.
4. The two reports: the same bytes. On a difference, the first lines that differ are printed.
Each run starts on a fresh profile of its own. The exit status is 0 only when every step passes.
"""
import argparse
import difflib
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
TOOLS = os.path.join(ROOT, "tools", "tubekit.py")
REPORT = "game_report.json"


def step(title, cmd):
    print(f"==== {title}")
    print("  " + " ".join(f'"{c}"' if " " in c else c for c in cmd))
    sys.stdout.flush()
    code = subprocess.call(cmd)
    print(f"==== {title}: {'PASS' if code == 0 else 'FAIL (exit %d)' % code}")
    return code


def compare(a, b):
    """(the same bytes, a few lines of the difference)"""
    if not (os.path.isfile(a) and os.path.isfile(b)):
        return False, "a report is missing: " + ", ".join(p for p in (a, b) if not os.path.isfile(p))
    with open(a, "rb") as f:
        x = f.read()
    with open(b, "rb") as f:
        y = f.read()
    if x == y:
        return True, "%d bytes each" % len(x)
    diff = difflib.unified_diff(x.decode("utf-8", "replace").splitlines(), y.decode("utf-8", "replace").splitlines(),
                                "with TubeKit", "without TubeKit", lineterm="", n=1)
    return False, "\n".join(list(diff)[:40])


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--retubed", required=True)
    ap.add_argument("--tubekit", help="the TubeKit.dll for the run with TubeKit (default: as tubekit.py test finds it)")
    ap.add_argument("--out", default=os.path.join(ROOT, "tests", "_out", "campaigns_control"))
    a = ap.parse_args(argv)
    out = os.path.abspath(a.out)
    py = sys.executable
    results = []
    cmd = [py, TOOLS, "test", "--retubed", a.retubed, "--project", os.path.join(HERE, "mod"), "--suite", "campaigns-game",
           "--out", os.path.join(out, "with")]
    if a.tubekit:
        cmd += ["--tubekit", a.tubekit]
    results.append(step("1. the report with TubeKit and the custom campaigns", cmd))
    build_out = os.path.join(out, "plain_build")
    results.append(step("2. building the report without TubeKit",
                        [py, os.path.join(HERE, "plain", "build_plain.py"), "--retubed", a.retubed, "--out", build_out]))
    dll = os.path.join(build_out, "TubeKitCampaignsPlain", "TubeKitCampaignsPlain.dll")
    if results[-1] != 0 or not os.path.isfile(dll):
        return 1
    results.append(step("3. the report in the game without TubeKit",
                        [py, TOOLS, "test", "--retubed", a.retubed, "--without-tubekit", "--mod", dll,
                         "--suite", "tubekit.test.campaigns.plain:game", "--out", os.path.join(out, "without")]))
    same, detail = compare(os.path.join(out, "with", REPORT), os.path.join(out, "without", REPORT))
    print("==== 4. the two reports are the same bytes: " + ("PASS" if same else "FAIL"))
    print("  " + detail.replace("\n", "\n  "))
    ok = all(c == 0 for c in results) and same
    print("PASS: the game's own campaign and free play are the same with TubeKit's campaigns and without TubeKit" if ok else "FAIL: see the steps above")
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
