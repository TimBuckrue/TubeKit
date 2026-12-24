"""Copies TubeKit's Unity-free reader sources into the Unity package's Editor\\Shared folder.

    python tools\\sync_unity_shared.py            writes the copies
    python tools\\sync_unity_shared.py --check    exits 1 and names each copy that differs from its original

Each copy is its original, byte for byte, with one line added in front that names the original. The copies are never
edited in the package: edit the original and run this again. Standard library only.

The level features' shared parts (src\\Levels\\Features\\<Name>\\*.cs, not the .Game.cs part) are found by
themselves, so a new feature adds no line here. A new copy gets its Unity .meta file, with an ID made from its name.
"""
import argparse
import glob
import hashlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, ".."))
SHARED = os.path.join(ROOT, "unity", "com.retubed.tubekit", "Editor", "Shared")

# the originals, relative to the repository, with backslashes as the added line names them
ORIGINALS = [
    "src\\Items\\Backend\\PackageModel.cs",
    "src\\Items\\Backend\\PackageJson.cs",
    "src\\Items\\Backend\\PackageReader.cs",
    "src\\Items\\Backend\\WavReader.cs",
    "src\\Items\\Backend\\MaterialRules.cs",
    "src\\Items\\Backend\\Hands\\HandJoints.cs",
    "src\\Items\\Backend\\Hands\\HandChange.cs",
    "src\\Items\\Backend\\Hands\\HandGrabTurn.cs",
    "src\\Import\\Backend\\ImportFiles.cs",
    "src\\Vendo\\Backend\\VendoMath.cs",
    "src\\Vendo\\Backend\\HubMath.cs",
    "src\\Sounds\\Backend\\SoundFile.cs",
    "src\\Levels\\Backend\\LevelReader.cs",
    "src\\Items\\Backend\\Templates\\MagazineStack.cs",
    "src\\Levels\\Backend\\LevelFeature.cs",
    "src\\Levels\\Backend\\LevelFeatureList.cs",
    "src\\Levels\\Backend\\LevelRules.cs",
]


def feature_originals():
    """each level feature's shared part, relative to the repository, sorted"""
    found = glob.glob(os.path.join(ROOT, "src", "Levels", "Features", "*", "*.cs"))
    return sorted("\\".join(os.path.relpath(f, ROOT).split(os.sep)) for f in found if not f.endswith(".Game.cs"))


ORIGINALS = ORIGINALS + feature_originals()


def header(rel):
    return ("// COPY of " + rel + " (TubeKit). Do not edit here: edit the original and run "
            "tools\\sync_unity_shared.py.\n").encode("ascii")


def expected(rel):
    with open(os.path.join(ROOT, *rel.split("\\")), "rb") as f:
        return header(rel) + f.read()


def copy_path(rel):
    return os.path.join(SHARED, rel.split("\\")[-1])


def differing():
    """the copies that are missing or differ from what this tool writes, as (copy name, reason)"""
    out = []
    for rel in ORIGINALS:
        p = copy_path(rel)
        if not os.path.isfile(p):
            out.append((os.path.basename(p), "missing"))
            continue
        with open(p, "rb") as f:
            have = f.read()
        if have != expected(rel):
            out.append((os.path.basename(p), "differs from " + rel))
    return out


def meta(name):
    """a Unity .meta for a copy that has none: its ID is the MD5 of its name, so every checkout makes the same"""
    guid = hashlib.md5(("TubeKit shared copy " + name).encode("utf-8")).hexdigest()
    return ("fileFormatVersion: 2\nguid: " + guid + "\n").encode("ascii")


def write_all():
    os.makedirs(SHARED, exist_ok=True)
    changed = []
    for rel in ORIGINALS:
        p = copy_path(rel)
        if not os.path.isfile(p + ".meta"):
            with open(p + ".meta", "wb") as f:
                f.write(meta(os.path.basename(p)))
        want = expected(rel)
        try:
            with open(p, "rb") as f:
                if f.read() == want:
                    continue
        except OSError:
            pass
        tmp = p + ".tmp"
        with open(tmp, "wb") as f:
            f.write(want)
        os.replace(tmp, p)
        changed.append(os.path.basename(p))
    return changed


def main(argv=None):
    ap = argparse.ArgumentParser(description="Copy TubeKit's Unity-free reader sources into the Unity package.")
    ap.add_argument("--check", action="store_true", help="only compare, and exit 1 when a copy differs")
    a = ap.parse_args(argv)
    if a.check:
        bad = differing()
        for name, why in bad:
            print(f"Editor\\Shared\\{name}: {why}. Run python tools\\sync_unity_shared.py.")
        if not bad:
            print(f"The {len(ORIGINALS)} shared copies match their originals.")
        return 1 if bad else 0
    changed = write_all()
    print(("Updated " + ", ".join(changed) + ".") if changed else f"The {len(ORIGINALS)} shared copies were already current.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
