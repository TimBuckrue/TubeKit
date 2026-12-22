"""The first game, H3VR (Steam app 450540, Unity 5.6.7f1): finding its install, its build, its scene list, and its
files. Read only: nothing here writes into the install.

Finding the install and reading files are separate. Every reader in tubekit_py.unity takes a plain file path, so the
same code reads a first-game mod's own bundles, wherever they are."""
import hashlib
import os

from . import steam
from .progress import joined

APPID = "450540"
FOLDER = "H3VR"
DATA = "h3vr_Data"
STREAMING = os.path.join(DATA, "StreamingAssets")
# what a folder needs to count as an install: the files every reader of the scene list and shared assets opens
NEEDED = ("globalgamemanagers", "sharedassets0.assets")


def missing_files(folder, needed=NEEDED):
    """what this folder lacks to be an H3VR install: [] when nothing"""
    data = os.path.join(folder, DATA)
    if not os.path.isdir(data):
        return [DATA]
    return [n for n in needed if not os.path.isfile(os.path.join(data, n))]


def _fix(d):
    if os.path.basename(d).lower() in ("h3vr_data", "h3vr.exe"):
        return os.path.dirname(d)
    return d


def find_h3vr(override=None, registry=steam.read_registry, log=print, use_steam=True,
              default_steam=steam.DEFAULT_STEAM, needed=NEEDED):
    """(install folder, how it was found) or (None, why not). override: a folder the player or author gave (the
    install, its h3vr_Data, or h3vr.exe); a wrong one falls back to Steam."""
    return steam.find_app(APPID, lambda d: missing_files(d, needed), override=override, registry=registry, log=log,
                          steam=use_steam, default_steam=default_steam, folder_name=FOLDER, what="H3VR",
                          fix_override=_fix)


def not_found_message(why):
    """the one line a player reads when H3VR is not there"""
    return ("H3VR was not found. " + why + " Install H3VR through Steam, or give its folder with --h3vr "
            "(the folder that has h3vr_Data in it).")


def data_dir(install):
    return os.path.join(install, DATA)


def bundle_path(install, name):
    """a bundle of the first game's StreamingAssets folder, by name"""
    return os.path.join(install, STREAMING, name)


def build_id(install):
    """Steam's build id of the install, or None"""
    return steam.app_build(install, APPID)


def sha1_file(path):
    h = hashlib.sha1()
    with open(path, "rb") as f:
        while True:
            b = f.read(1 << 24)
            if not b:
                break
            h.update(b)
    return h.hexdigest()


def scene_levels(install):
    """the build's scene list ({scene path: 'levelN'}) and the Unity version, from globalgamemanagers"""
    import UnityPy
    env = UnityPy.load(os.path.join(data_dir(install), "globalgamemanagers"))
    for o in env.objects:
        if o.type.name == "BuildSettings":
            t = o.read_typetree()
            return {s: "level%d" % i for i, s in enumerate(t["scenes"])}, t.get("m_Version")
    raise RuntimeError("globalgamemanagers has no BuildSettings")


def unity_version(install):
    """the Unity version the install was built with, read from its globalgamemanagers header"""
    from .unity.files import peek_unity_version
    return peek_unity_version(os.path.join(data_dir(install), "globalgamemanagers"))


def describe(install):
    """a short record of the install for logs and reports: no local path in it"""
    return {"game": "H3VR", "appid": APPID, "steam_build": build_id(install), "unity": unity_version(install)}


def check_files(install, names, known_builds, log=print):
    """Compares files of h3vr_Data with the builds a converter was verified against.

    known_builds: {steam build id: {file name: (size, sha1)}}. Returns (recognized build id or None, {name: (size,
    sha1)}, [differences]). A build that is not known is not refused: the caller warns and converts by names."""
    data = data_dir(install)
    files = {}
    for n in names:
        p = os.path.join(data, n)
        files[n] = (os.path.getsize(p), sha1_file(p)) if os.path.isfile(p) else None
    match = None
    for bid, kb in known_builds.items():
        if all(files.get(k) == tuple(v) for k, v in kb.items()):
            match = bid
    diffs = []
    if not match and known_builds:
        build = build_id(install)
        ref = known_builds.get(build or "") or next(iter(known_builds.values()))
        for k, v in ref.items():
            got = files.get(k)
            if got != tuple(v):
                diffs.append(f"{k}: {got[0] if got else 'missing'} bytes (expected {v[0]})")
        log(f"This H3VR install is Steam build {build or 'unknown'}, not one this was verified against "
            f"({joined(known_builds)}). Differences: " + "; ".join(diffs))
    return match, files, diffs


def open_files(install, names, follow_externals=True, rounds=3):
    """UnityPy environment over files of h3vr_Data by name, with the files they refer to (followed up to rounds
    steps). Returns (env, {file name: SerializedFile})."""
    import UnityPy
    data = data_dir(install)
    want = list(names)
    env, files = None, {}
    for _ in range(max(1, rounds)):
        env = UnityPy.load(*[os.path.join(data, n) for n in dict.fromkeys(want) if os.path.isfile(os.path.join(data, n))])
        files = {k.replace("\\", "/").split("/")[-1]: v for k, v in env.files.items()}
        if not follow_externals:
            break
        more = []
        for f in files.values():
            for e in getattr(f, "externals", []):
                n = e.path.replace("\\", "/").split("/")[-1]
                if n not in want and os.path.isfile(os.path.join(data, n)):
                    more.append(n)
        if not more:
            break
        want += more
    from .unity import textures
    textures.add_stream_dir(data)
    return env, files
