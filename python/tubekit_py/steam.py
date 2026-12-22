"""Finding a game installed through Steam: Steam's own folders (from the registry), its libraries
(libraryfolders.vdf, both formats), and the game's app manifest (appmanifest_<appid>.acf, its "installdir"). Read
only. Every step is logged, so a player's log says where it looked.

The registry is a parameter (a function (key, value) -> string or None), so tests run on made-up PCs."""
import os
import re

from .progress import joined

DEFAULT_STEAM = r"C:\Program Files (x86)\Steam"
REGISTRY = ((r"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath"),
            (r"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath"),
            (r"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam", "InstallPath"))


def read_registry(key, value):
    """a string value from the Windows registry, or None"""
    try:
        import winreg
    except ImportError:
        return None
    hive, _, sub = key.partition("\\")
    try:
        with winreg.OpenKey(getattr(winreg, hive), sub) as k:
            v, _ = winreg.QueryValueEx(k, value)
            return v if isinstance(v, str) and v.strip() else None
    except OSError:
        return None


def parse_vdf(text):
    """Valve's KeyValues text (libraryfolders.vdf, appmanifest_*.acf) as nested dicts with lower-case keys. A damaged
    file gives what could be read."""
    tokens = re.findall(r'"((?:[^"\\]|\\.)*)"|([{}])', text)
    root, stack, key = {}, [], None
    cur = root
    for s, brace in tokens:
        if brace == "{":
            child = {}
            if key is not None:
                cur[key.lower()] = child
            stack.append(cur)
            cur, key = child, None
        elif brace == "}":
            if not stack:
                break
            cur, key = stack.pop(), None
        elif key is None:
            key = s
        else:
            cur[key.lower()] = s.replace("\\\\", "\\").replace('\\"', '"')
            key = None
    return root


def read_text(path):
    try:
        with open(path, encoding="utf-8", errors="replace") as f:
            return f.read()
    except OSError:
        return None


def same_path(a, b):
    return os.path.normcase(os.path.normpath(a)) == os.path.normcase(os.path.normpath(b))


def steam_roots(registry=read_registry, log=print):
    """Steam's own folders named in the registry (HKCU SteamPath, then HKLM InstallPath)"""
    out = []
    for key, value in REGISTRY:
        v = registry(key, value)
        if not v:
            continue
        p = os.path.normpath(v)
        if any(same_path(p, x) for x in out):
            continue
        if os.path.isdir(p):
            log(f"The registry says Steam is in {p}.")
            out.append(p)
        else:
            log(f"The registry names Steam's folder {p}, but it does not exist.")
    if not out:
        log("The registry does not say where Steam is.")
    return out


def steam_libraries(root, log=print):
    """[(library folder, app ids it lists)] from <Steam>\\steamapps\\libraryfolders.vdf, Steam's own folder first"""
    libs = [(os.path.normpath(root), set())]
    found = False
    for vdf in (os.path.join(root, "steamapps", "libraryfolders.vdf"), os.path.join(root, "config", "libraryfolders.vdf")):
        text = read_text(vdf)
        if text is None:
            continue
        found = True
        top = parse_vdf(text)
        body = top.get("libraryfolders") or next(iter(top.values()), {})
        if not isinstance(body, dict):
            continue
        for k, v in body.items():
            if isinstance(v, dict):
                apps = set(v.get("apps", {}).keys()) if isinstance(v.get("apps"), dict) else set()
                path = v.get("path")
            elif k.isdigit() and isinstance(v, str):
                path, apps = v, set()
            else:
                continue
            if not path:
                continue
            path = os.path.normpath(path)
            for i, (p, a) in enumerate(libs):
                if same_path(p, path):
                    libs[i] = (p, a | apps)
                    break
            else:
                libs.append((path, apps))
    if not found:
        log(f"Steam's library list is not in {root}. Only Steam's own folder is searched.")
    return libs


def app_folder(lib, appid, what, log=print):
    """the app's folder in one Steam library, from its app manifest ("installdir"), or None"""
    steamapps = os.path.join(lib, "steamapps")
    acf = os.path.join(steamapps, "appmanifest_%s.acf" % appid)
    text = read_text(acf)
    if text is None:
        return None
    st = parse_vdf(text).get("appstate", {})
    installdir = st.get("installdir") if isinstance(st, dict) else None
    if not installdir:
        log(f"Steam's app manifest {acf} names no install folder.")
        return None
    d = os.path.join(steamapps, "common", installdir)
    log(f"Steam's app manifest in {lib} says {what} is in {d}.")
    return d


def app_build(install, appid):
    """the Steam build id from the app manifest beside the install, or None"""
    steamapps = os.path.dirname(os.path.dirname(os.path.abspath(install)))
    text = read_text(os.path.join(steamapps, "appmanifest_%s.acf" % appid))
    if text is None:
        return None
    m = re.search(r'"buildid"\s+"(\d+)"', text)
    return m.group(1) if m else None


def find_app(appid, missing, override=None, registry=read_registry, log=print, steam=True,
             default_steam=DEFAULT_STEAM, folder_name=None, what="the game", fix_override=None):
    """(install folder, how it was found) or (None, why not).

    missing(folder) -> list of what the folder lacks ([] when it is a complete install). Looks, in this order, in: the
    folder given (a setting or a command-line option), every Steam library through Steam's folder in the registry,
    its libraryfolders.vdf, and the app manifest, then Steam's standard folder. folder_name is the usual folder name
    under steamapps\\common, tried when there is no app manifest. fix_override(path) may turn a path the player gave
    (such as the game's exe) into the install folder."""
    if override:
        d = os.path.abspath(override.strip().strip('"'))
        if fix_override:
            d = fix_override(d)
        miss = missing(d)
        if not miss:
            log(f"{what} is in {d}, the folder given.")
            return d, "the folder given"
        log(f"The folder given, {d}, is not an install of {what}. It lacks {joined(miss)}. Looking in Steam instead.")
    if not steam:
        return None, "Steam was not searched."
    tried, seen = [], []
    roots = steam_roots(registry, log)
    if default_steam and not any(same_path(r, default_steam) for r in roots):
        if os.path.isdir(default_steam):
            log(f"Trying Steam's standard folder, {default_steam}.")
            roots.append(default_steam)
    for root in roots:
        libs = steam_libraries(root, log)
        new = [(p, a) for p, a in libs if not any(same_path(p, s) for s in seen)]
        seen += [p for p, _ in new]
        if new:
            log(("Steam's library is " if len(new) == 1 else "Steam's libraries are ") + joined(p for p, _ in new) + ".")
        new.sort(key=lambda x: str(appid) not in x[1])         # a library that lists the app first
        for lib, apps in new:
            if not os.path.isdir(lib):
                log(f"The Steam library {lib} is not there. Its drive may be unplugged.")
                continue
            cands = []
            d = app_folder(lib, appid, what, log)
            if d:
                cands.append(d)
            if folder_name:
                plain = os.path.join(lib, "steamapps", "common", folder_name)
                if not any(same_path(plain, c) for c in cands):
                    cands.append(plain)
            for c in cands:
                tried.append(c)
                miss = missing(c)
                if not miss:
                    log(f"{what} is in {c}.")
                    return c, "Steam library " + lib
                if os.path.isdir(c):
                    log(f"{c} is there, but it is not a complete install of {what}. It lacks {joined(miss)}.")
    if not tried:
        return None, "Steam was not found."
    return None, "It is not in any of Steam's libraries. Places looked in: " + ", ".join(tried) + "."
