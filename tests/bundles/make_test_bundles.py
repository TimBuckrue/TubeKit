"""Makes the Bundles test's variants from the tiny shader bundle in tests\\bundles\\mod\\myshaders.bundle (built with Unity
6000.3.3f1 for StandaloneWindows64 with Vulkan, one shader "Hidden/MyMod/Glow", from the modding guide's recipe):

    tk_android.bundle   the same bundle, marked as built for Android (a bundle for the wrong platform)
    tk_copy.bundle      the same bundle under another internal name, so it loads beside the first one (for the test of
                        a missing required shader)

Runs on RETUBED's Python, which has UnityPy:
    C:\\RETUBED\\app\\python\\python.exe tests\\bundles\\make_test_bundles.py
The outputs are checked in. Run this again only when myshaders.bundle changes.
"""
import os
import sys

import UnityPy

HERE = os.path.dirname(os.path.abspath(__file__))
MOD = os.path.join(HERE, "mod")
ANDROID = 13


def variant(src, dst, platform, cab_suffix, bundle_name):
    env = UnityPy.load(src)
    f = env.file
    key = next(iter(f.files))
    sf = f.files[key]
    sf.target_platform = platform
    sf._m_target_platform = platform
    for o in env.objects:
        if o.type.name == "AssetBundle":
            t = o.read_typetree()
            t["m_Name"] = bundle_name
            t["m_AssetBundleName"] = bundle_name
            o.save_typetree(t)
    new_key = key[:-len(cab_suffix)] + cab_suffix
    f.files[new_key] = f.files.pop(key)
    with open(dst, "wb") as out:
        out.write(f.save(packer="lz4"))
    check = UnityPy.load(dst)
    (name, sfile), = check.file.files.items()
    print(f"{os.path.basename(dst)}: {name}, build target {sfile.target_platform}, Unity {sfile.unity_version}")


def main():
    src = os.path.join(MOD, "myshaders.bundle")
    if not os.path.isfile(src):
        sys.exit(f"{src} is missing")
    variant(src, os.path.join(MOD, "tk_android.bundle"), ANDROID, "7e570001", "tk_android.bundle")
    variant(src, os.path.join(MOD, "tk_copy.bundle"), 19, "7e570002", "tk_copy.bundle")


if __name__ == "__main__":
    main()
