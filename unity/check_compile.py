"""Compile the Unity package's C# without starting Unity.

    python unity\\check_compile.py [--unity "C:\\Program Files\\Unity 6000.3.3f1"]

Unity writes one compiler response file per assembly into the development project's Library when it compiles
(unity\\DevProject\\Library\\Bee\\artifacts\\1900b0aE.dag\\<assembly>.rsp). This script takes those files, swaps in the
sources that are on disk now, and runs Unity's own compiler on them, in order: TubeKit.Unity (Runtime), TubeKit.Unity.Editor
(Editor), TubeKit.Unity.DevTests (the development project's tests). It needs the development project to have been opened
by Unity once. It checks C# only: shaders, assets, and .meta files are Unity's to check.

Exit status 0 only when every assembly compiles without errors. Warnings are printed.
"""
import argparse
import glob
import os
import re
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.join(HERE, "DevProject")
DAG = os.path.join(PROJECT, "Library", "Bee", "artifacts", "1900b0aE.dag")
OUT = os.path.join(HERE, "_check", str(os.getpid()))      # one folder per run: several may run at once
PACKAGE = os.path.join(HERE, "com.retubed.tubekit")

# assembly -> the folders its sources come from (every .cs below them)
ASSEMBLIES = [
    ("TubeKit.Unity", [os.path.join(PACKAGE, "Runtime")]),
    ("TubeKit.Unity.Editor", [os.path.join(PACKAGE, "Editor")]),
    ("TubeKit.Unity.DevTests", [os.path.join(PROJECT, "Assets", "TubeKitTests", "Editor")]),
]
OURS = {name for name, _ in ASSEMBLIES}


def sources(folders):
    out = []
    for f in folders:
        out += glob.glob(os.path.join(f, "**", "*.cs"), recursive=True)
    return sorted(set(out))


def compile_one(name, folders, csc):
    rsp = os.path.join(DAG, name + ".rsp")
    if not os.path.isfile(rsp):
        print(f"{name}: no response file. Open unity\\DevProject in Unity once (or ask the lead to), then run this again.")
        return False
    keep = []
    with open(rsp, encoding="utf-8-sig") as f:
        for line in f.read().splitlines():
            s = line.strip()
            if not s:
                continue
            low = s.lower()
            if low.startswith(("-out:", "-refout:", "/additionalfile:", "-additionalfile:", "-analyzer:", "/analyzer:",
                               "-analyzerconfig:", "/analyzerconfig:", "-ruleset:")):
                continue
            if s.startswith('"') and low.rstrip('"').endswith(".cs"):
                continue                                    # a source file: replaced below
            m = re.match(r'^-r:"(.*?)([^/\\"]+)\.ref\.dll"$', s)
            if m and m.group(2) in OURS:
                s = '-r:"' + os.path.join(OUT, m.group(2) + ".ref.dll").replace("\\", "/") + '"'
            keep.append(s)
    srcs = sources(folders)
    if not srcs:
        print(f"{name}: no sources")
        return False
    keep.append('-out:"' + os.path.join(OUT, name + ".dll").replace("\\", "/") + '"')
    keep.append('-refout:"' + os.path.join(OUT, name + ".ref.dll").replace("\\", "/") + '"')
    keep += ['"' + s.replace("\\", "/") + '"' for s in srcs]
    mine = os.path.join(OUT, name + ".rsp")
    with open(mine, "w", encoding="utf-8") as f:
        f.write("\n".join(keep) + "\n")
    p = subprocess.run(["dotnet", csc, "-noconfig", "@" + mine], cwd=PROJECT, capture_output=True, text=True)
    lines = [l for l in (p.stdout + p.stderr).splitlines() if l.strip()]
    errors = [l for l in lines if re.search(r"\berror\b", l)]
    warnings = [l for l in lines if re.search(r"\bwarning CS", l)]
    for l in errors + warnings:
        print(l.replace(HERE + os.sep, "").replace(HERE.replace("\\", "/") + "/", ""))
    ok = p.returncode == 0 and not errors
    print(f"{name}: {'ok' if ok else 'FAILED'}, {len(srcs)} sources, {len(errors)} errors, {len(warnings)} warnings")
    return ok


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--unity", default=r"C:\Program Files\Unity 6000.3.3f1", help="the Unity install folder")
    a = ap.parse_args()
    csc = os.path.join(a.unity, "Editor", "Data", "DotNetSdkRoslyn", "csc.dll")
    if not os.path.isfile(csc):
        sys.exit(f"Unity's compiler was not found at {csc}. Pass --unity.")
    os.makedirs(OUT, exist_ok=True)
    ok = True
    for name, folders in ASSEMBLIES:
        if not compile_one(name, folders, csc):
            ok = False
            break                                           # the next assembly needs this one
    shutil.rmtree(OUT, ignore_errors=True)
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
