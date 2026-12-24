"""A real check of TubeKit for Unity copied under Assets, and of Use RETUBED's Copy, in a scratch Unity project. For the
lead: this script never starts Unity, it makes the project and prints the Unity commands to run, in order, then reads
what they wrote.

    python tests\\tools\\switch_check.py make <new folder> --retubed C:\\RETUBED [--unity "C:\\Program Files\\Unity 6000.3.3f1"]
    (run the three printed Unity commands)
    python tests\\tools\\switch_check.py check <the same folder> --retubed C:\\RETUBED

make writes a project as unity-new does, with the first mod "Switch Check", then takes TubeKit's line out of its
manifest and copies this repository's package under Assets\\TubeKit\\com.retubed.tubekit, .meta files included: the
setup of a maker who dragged the package into the project. RETUBED's TubeKit must be this branch's (tubekit.py
kit-install), so the copy in RETUBED has unity-use and the same script IDs.

The Unity commands, each adding its summary line to switch_check.txt in the project:
  a. Set Up Project and a build of Switch Check on the copy under Assets: "build: ok" (the maker's case)
  b. TubeKitCommandLine.UseRetubedCopy, the switch without its question: "use-retubed-copy: ok"
  c. a build of Switch Check on RETUBED's copy: "build: ok"
check then reads the three lines and looks at the project: the copy under Assets gone (in the Recycle Bin), the
manifest naming RETUBED's copy with the reference unity-new writes. Exit 0 only when everything holds.
"""
import argparse
import json
import os
import re
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _env  # noqa: E402

from tk import unitynew  # noqa: E402

PACKAGE = os.path.join(_env.ROOT, "unity", "com.retubed.tubekit")
NAME = "Switch Check"
RESULT = "switch_check.txt"
WANT = ["build: ok", "use-retubed-copy: ok", "build: ok"]


def retubed_copy(retubed):
    return os.path.join(retubed, "recompdata", "mods", "BepInEx", "plugins", "H3VR2-TubeKit", "unity", unitynew.PACKAGE)


def version(folder):
    try:
        with open(os.path.join(folder, "package.json"), encoding="utf-8-sig") as f:
            return json.load(f).get("version")
    except (OSError, ValueError):
        return None


def guids(folder):
    out = {}
    for dp, _, fns in os.walk(folder):
        for fn in fns:
            if fn.endswith(".cs.meta"):
                p = os.path.join(dp, fn)
                with open(p, encoding="utf-8") as f:
                    m = re.search(r"^guid:\s*([0-9a-fA-F]{32})", f.read(), re.M)
                if m:
                    out[os.path.relpath(p, folder).lower()] = m.group(1).lower()
    return out


def make(a):
    dest = os.path.abspath(a.folder)
    ret = retubed_copy(a.retubed)
    tools = os.path.join(a.retubed, "recompdata", "mods", "BepInEx", "plugins", "H3VR2-TubeKit", "tools", "tk", "unitynew.py")
    problems = []
    if not unitynew.is_package(ret):
        problems.append(f"No TubeKit for Unity at {ret}. Install this branch's TubeKit: tubekit.py kit-install --retubed {a.retubed}")
    else:
        with open(tools, encoding="utf-8") as f:
            if "def use(" not in f.read():
                problems.append(f"RETUBED's TubeKit has no unity-use. Install this branch's TubeKit: tubekit.py kit-install --retubed {a.retubed}")
        if version(ret) != version(PACKAGE):
            problems.append(f"RETUBED's TubeKit for Unity is {version(ret)}, this branch's is {version(PACKAGE)}.")
        mine, theirs = guids(PACKAGE), guids(ret)
        differ = sorted(k for k in set(mine) & set(theirs) if mine[k] != theirs[k])
        print(f"script IDs: {len(set(mine) & set(theirs))} scripts in both copies, {len(differ)} with another ID")
        if differ:
            problems.append("These scripts have other IDs in RETUBED's copy: " + ", ".join(differ[:5]))
    if problems:
        for p in problems:
            print(p)
        return 1
    unitynew.make(dest, name=NAME, package=PACKAGE, say=lambda s: None)
    man = os.path.join(dest, "Packages", "manifest.json")
    with open(man, encoding="utf-8") as f:
        doc = json.load(f)
    del doc["dependencies"][unitynew.PACKAGE]
    unitynew.write_text(man, json.dumps(doc, indent=2) + "\n")
    shutil.copytree(PACKAGE, os.path.join(dest, "Assets", "TubeKit", unitynew.PACKAGE),
                    ignore=shutil.ignore_patterns("__pycache__", "*.pyc"))
    print(f"Project in {dest}, TubeKit for Unity {version(PACKAGE)} under Assets\\TubeKit, none in the manifest.")
    unity = os.path.join(a.unity, "Editor", "Unity.exe")
    res = os.path.join(dest, RESULT)
    common = f"& $U -batchmode -projectPath $P"
    print()
    print("Run in PowerShell, in this order. Each waits for Unity to end.")
    print()
    print(f"$env:TUBEKIT_RETUBED = '{os.path.abspath(a.retubed)}'")
    print(f"$U = '{unity}'")
    print(f"$P = '{dest}'")
    print(f'{common} -executeMethod TubeKit.Unity.Editor.TubeKitCommandLine.Run -tubekitSetup -tubekitProfile "{NAME}" '
          f'-tubekitStep build -tubekitResult "$P\\{RESULT}" -logFile "$P\\a_build_on_assets_copy.log" | Out-Null')
    print(f'{common} -executeMethod TubeKit.Unity.Editor.TubeKitCommandLine.UseRetubedCopy '
          f'-tubekitResult "$P\\{RESULT}" -logFile "$P\\b_use_retubed_copy.log" | Out-Null')
    print(f'{common} -executeMethod TubeKit.Unity.Editor.TubeKitCommandLine.Run -tubekitProfile "{NAME}" '
          f'-tubekitStep build -tubekitResult "$P\\{RESULT}" -logFile "$P\\c_build_on_retubed_copy.log" | Out-Null')
    print(f"Get-Content \"$P\\{RESULT}\"")
    print()
    print(f"Then: python tests\\tools\\switch_check.py check \"{dest}\" --retubed {a.retubed}")
    if os.path.exists(res):
        os.remove(res)
    return 0


def check(a):
    dest = os.path.abspath(a.folder)
    ok = True

    def say(good, text):
        nonlocal ok
        ok = ok and good
        print(("PASS " if good else "FAIL ") + text)

    try:
        with open(os.path.join(dest, RESULT), encoding="utf-8") as f:
            lines = [ln.strip() for ln in f.read().splitlines() if ln.strip()]
    except OSError:
        lines = []
    for i, (step, want) in enumerate(zip("abc", WANT)):
        got = lines[i] if i < len(lines) else "(no line)"
        say(got == want, f"{step}: {got}")
    say(len(lines) == 3, f"{len(lines)} lines in {RESULT}")
    copy = os.path.join(dest, "Assets", "TubeKit", unitynew.PACKAGE)
    say(not os.path.exists(copy), "the copy under Assets is gone")
    with open(os.path.join(dest, "Packages", "manifest.json"), encoding="utf-8") as f:
        ref = json.load(f)["dependencies"].get(unitynew.PACKAGE)
    want = unitynew.file_reference(retubed_copy(a.retubed), os.path.join(dest, "Packages"))
    say(ref == want, f"the manifest names RETUBED's copy: {ref}")
    for log in ("a_build_on_assets_copy.log", "c_build_on_retubed_copy.log"):
        try:
            with open(os.path.join(dest, log), encoding="utf-8", errors="replace") as f:
                text = f.read()
        except OSError:
            text = ""
        say(bool(text) and "TubeKit for Unity is missing" not in text and "templates are missing" not in text,
            f"{log}: read, and no missing template in it")
    print("switch check: " + ("ok" if ok else "failed"))
    return 0 if ok else 1


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)
    m = sub.add_parser("make")
    m.add_argument("folder")
    m.add_argument("--retubed", required=True)
    m.add_argument("--unity", default=r"C:\Program Files\Unity 6000.3.3f1")
    m.set_defaults(func=make)
    c = sub.add_parser("check")
    c.add_argument("folder")
    c.add_argument("--retubed", required=True)
    c.set_defaults(func=check)
    a = ap.parse_args(argv)
    if a.cmd == "make" and os.path.exists(a.folder) and os.listdir(a.folder):
        print(f"{os.path.abspath(a.folder)} is not empty. Give a new folder.")
        return 2
    return a.func(a)


if __name__ == "__main__":
    sys.exit(main())
