"""Compile TubeKit (src\\**\\*.cs) into TubeKit.dll with RETUBED's own compiler, against a game's managed assemblies
and BepInEx. No .NET SDK is needed.

    python build.py --game <RETUBED game folder, or its RETUBED_Data\\Managed> --bepinex <BepInEx folder>
                    --roslyn <folder with csc.dll> --dotnet <dotnet.exe> [--release] [--out <dir>] [--strict]

    python build.py --retubed <RETUBED folder> [--release] [--out <dir>] [--strict]

--retubed C:\\RETUBED stands for --game C:\\RETUBED\\recompdata\\game --bepinex C:\\RETUBED\\recompdata\\mods\\BepInEx
--roslyn C:\\RETUBED\\app\\tools\\roslyn --dotnet C:\\RETUBED\\app\\dotnet\\dotnet.exe.

The developer build goes to build\\TubeKit.dll, with build\\TubeKit.xml (the doc comments, read by the reference
generator). --release makes the players' build in build\\release and defines RELEASE. Nothing of the game or BepInEx
is copied or embedded: they are references only.

References: every managed DLL of the game's Managed folder (its own mscorlib: -nostdlib), BepInEx.dll and 0Harmony.dll.
Exit status 0 only when there are no errors, and with --strict also no warnings. Every public member needs a doc
comment: a missing one is warning CS1591.
"""
import argparse
import glob
import os
import struct
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, ".."))
SRC = os.path.join(ROOT, "src")
NAME = "TubeKit"


def is_managed(path):
    """a PE file with a CLI (.NET) header"""
    try:
        with open(path, "rb") as f:
            d = f.read(4096)
        if d[:2] != b"MZ":
            return False
        pe = struct.unpack_from("<I", d, 0x3C)[0]
        if d[pe:pe + 4] != b"PE\0\0":
            return False
        opt = pe + 24
        magic = struct.unpack_from("<H", d, opt)[0]
        dd = opt + (96 if magic == 0x10B else 112)
        rva, size = struct.unpack_from("<II", d, dd + 14 * 8)
        return rva != 0 and size != 0
    except (OSError, struct.error):
        return False


def managed_dir(path):
    if os.path.isfile(os.path.join(path, "mscorlib.dll")):
        return os.path.abspath(path)
    found = sorted(glob.glob(os.path.join(path, "*_Data", "Managed")))
    if found and os.path.isfile(os.path.join(found[0], "mscorlib.dll")):
        return os.path.abspath(found[0])
    sys.exit(f"{path}: no Managed folder with mscorlib.dll (give the game folder or its *_Data\\Managed)")


def core_dir(path):
    for d in (os.path.join(path, "core"), os.path.join(path, "BepInEx", "core"), path):
        if os.path.isfile(os.path.join(d, "BepInEx.dll")) and os.path.isfile(os.path.join(d, "0Harmony.dll")):
            return os.path.abspath(d)
    sys.exit(f"{path}: no BepInEx core folder (BepInEx.dll, 0Harmony.dll) in it")


def find_csc(root):
    if os.path.isfile(root) and root.endswith("csc.dll"):
        return root
    for pat in ("csc.dll", "*/csc.dll", "*/*/csc.dll", "*/*/*/csc.dll", "*/*/*/*/csc.dll"):
        hits = sorted(glob.glob(os.path.join(root, pat)))
        if hits:
            return hits[0]
    sys.exit(f"{root}: no csc.dll below it")


def sources():
    out = []
    for dirpath, dirs, files in os.walk(SRC):
        dirs.sort()
        out += [os.path.join(dirpath, f) for f in sorted(files) if f.endswith(".cs")]
    return out


def references(game, bepinex):
    managed, core = managed_dir(game), core_dir(bepinex)
    refs = [f for f in sorted(glob.glob(os.path.join(managed, "*.dll"))) if is_managed(f)]
    return refs + [os.path.join(core, "BepInEx.dll"), os.path.join(core, "0Harmony.dll")]


def compile_dll(refs, srcs, out, csc, dotnet, defines=(), doc=None, extra=()):
    """runs csc; returns (ok, errors, warnings, text)"""
    os.makedirs(os.path.dirname(out), exist_ok=True)
    rsp = os.path.splitext(out)[0] + ".rsp"
    lines = ["-nologo", "-nostdlib+", "-noconfig", "-target:library", "-optimize+", "-deterministic", "-langversion:9.0",
             "-nowarn:CS1701,CS1702", "-warn:4", f'-out:"{out}"'] + [f"-define:{d}" for d in defines] + \
        ([f'-doc:"{doc}"'] if doc else []) + list(extra) + [f'-r:"{r}"' for r in refs] + [f'"{s}"' for s in srcs]
    with open(rsp, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
    if dotnet != "dotnet":
        env.update(DOTNET_ROOT=os.path.dirname(os.path.abspath(dotnet)), DOTNET_MULTILEVEL_LOOKUP="0", DOTNET_ROLL_FORWARD="Major")
    r = subprocess.run([dotnet, csc, "-noconfig", "@" + rsp], capture_output=True, encoding="utf-8", errors="replace", env=env)
    text = r.stdout + r.stderr
    errs = [ln for ln in text.splitlines() if ": error " in ln]
    warns = [ln for ln in text.splitlines() if ": warning " in ln]
    ok = r.returncode == 0 and not errs and os.path.isfile(out)
    return ok, errs, warns, text


def resolve(a):
    """fills --game, --bepinex, --roslyn, --dotnet from --retubed"""
    if a.retubed:
        r = a.retubed
        a.game = a.game or os.path.join(r, "recompdata", "game")
        a.bepinex = a.bepinex or os.path.join(r, "recompdata", "mods", "BepInEx")
        a.roslyn = a.roslyn or os.path.join(r, "app", "tools", "roslyn")
        if a.dotnet in (None, "dotnet"):
            a.dotnet = os.path.join(r, "app", "dotnet", "dotnet.exe")
    missing = [n for n in ("game", "bepinex", "roslyn") if not getattr(a, n)]
    if missing:
        sys.exit("give --retubed, or all of --" + ", --".join(missing))
    a.dotnet = a.dotnet or "dotnet"
    return a


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--retubed", help="a RETUBED folder that has been set up once, with mods turned on")
    ap.add_argument("--game")
    ap.add_argument("--bepinex")
    ap.add_argument("--roslyn")
    ap.add_argument("--dotnet")
    ap.add_argument("--out", help="default: build, or build\\release with --release")
    ap.add_argument("--release", action="store_true", help="the players' build: defines RELEASE")
    ap.add_argument("--strict", action="store_true", help="fail on any warning too")
    a = resolve(ap.parse_args(argv))
    out_dir = a.out or os.path.join(ROOT, "build", "release" if a.release else "")
    out = os.path.join(os.path.abspath(out_dir), NAME + ".dll")
    refs = references(a.game, a.bepinex)
    srcs = sources()
    ok, errs, warns, text = compile_dll(refs, srcs, out, find_csc(a.roslyn), a.dotnet,
                                        defines=["RELEASE"] if a.release else [],
                                        doc=os.path.splitext(out)[0] + ".xml")
    for ln in warns:
        print(ln)
    if not ok:
        print("\n".join(errs[:80]) or text)
        print(f"{NAME}: compile failed ({len(errs)} errors, {len(warns)} warnings)")
        return 1
    print(f"{NAME}: {out} ({os.path.getsize(out):,} bytes); {len(srcs)} sources, {len(refs)} references; "
          f"{len(errs)} errors, {len(warns)} warnings")
    return 1 if a.strict and warns else 0


if __name__ == "__main__":
    sys.exit(main())
