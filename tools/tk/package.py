"""The packager: the players' zip, made and checked.

It builds the release, then makes dist\\<author>-<package name>-<version>.zip with manifest.json, the DLL, the
bundles, the item package, and the listed files, in a fixed order with fixed dates (the same files give the same zip).
It refuses, with one line for each problem, when:
  * a name breaks the Mods page's rule (letters, digits, and underscores; a version x.y.z);
  * the DLL is older than a source, not a release build, of another version than tubekit.json, or holds the self-test;
  * the DLL lacks [BepInPlugin], its GUID is not tubekit.json's, or it has no author or description;
  * it uses TubeKit without [BepInDependency("retubed.tubekit", "<minimum>")], or that minimum is not tubekit.json's,
    or is newer than the TubeKit it was built against;
  * it uses the first game's code (FistVR);
  * the zip would hold a file of the game, of BepInEx, of RETUBED, or TubeKit itself, a link, a path that leaves its
    folder, a build leftover, anything under cache, content converted from a source marked as not the author's own,
    or a template sheet, a hand sheet, an item sheet, or their pages (they describe the author's own game);
  * it would break the Mods page's limits (5,000 files, 512 MB a file, 1 GB in all).
Then, when the RETUBED folder has the Mods page's code, it installs the zip with it into a temporary folder and checks
what the Mods page would list: the name, version, author, description, folder, and no problem.
"""
import hashlib
import json
import os
import re
import shutil
import tempfile
import zipfile

from . import dllmeta, modbuild
from . import retubed as rt
from .common import NAME_PART, VERSION_RX, ToolError, is_link, rmtree, version_tuple
from .hands import is_hand_file
from .itemsheet import is_item_sheet_file
from .templates import is_sheet_file

TOOLS = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
STAMP = (2026, 1, 1, 0, 0, 0)
MAX_FILES, MAX_ONE, MAX_TOTAL = 5000, 512 << 20, 1 << 30
WARN_TOTAL = 200 << 20
TUBEKIT_GUID = "retubed.tubekit"
BEPINEX_FILES = {"winhttp.dll", "version.dll", "winmm.dll", "doorstop_config.ini", ".doorstop_version",
                 "bepinex.dll", "bepinex.preloader.dll", "bepinex.harmony.dll", "0harmony.dll", "0harmony20.dll",
                 "harmonyxinterop.dll", "mono.cecil.dll", "mono.cecil.mdb.dll", "mono.cecil.pdb.dll",
                 "mono.cecil.rocks.dll", "monomod.runtimedetour.dll", "monomod.utils.dll", "monomod.dll",
                 "tubekit.dll"}
GAME_FILES = {"retubed.exe", "unityplayer.dll", "unitycrashhandler64.exe", "baselib.dll", "gameassembly.dll",
              "globalgamemanagers", "resources.assets", "launch.py", "recomp_player.json"}
LEFTOVER_EXT = (".rsp", ".tmp", ".part", ".pdb", ".obj", ".ilk", ".cache", ".user", ".suo", ".pyc", ".log", ".bak")
LEFTOVER_DIRS = {"obj", "bin", "__pycache__", ".git", ".vs", ".idea", "cache", "selftest_out", "_stage"}
NOT_OWN_KEYS = {"shippable", "shareable", "own", "ownwork", "own_work", "authorsown", "authors_own", "redistributable"}


def zip_name(project):
    return f"{project.namespace}-{project.package_name}-{project.version}.zip"


def manifest(project):
    doc = {"name": project.package_name, "version_number": project.version,
           "description": project.description, "website_url": project.website or "",
           "dependencies": [f"H3VR2-TubeKit-{project.tubekit}"]}
    if project.github:
        doc["github"] = project.github          # RETUBED's Mods page offers this repository's newer releases
    if project.retubed_version:
        doc["retubed"] = project.retubed_version    # the oldest RETUBED it works with
    return json.dumps(doc, indent=2) + "\n"


def check_zip(path, project, dll_version):
    """the zip as written: its name, its manifest, and its plugin say the same version (and the same repository) ->
    problems. A release players update to is found by these three agreeing with the release's tag"""
    out = []
    m = re.match(r"^([A-Za-z0-9_]+)-([A-Za-z0-9_]+)-(\d+\.\d+\.\d+)\.zip$", os.path.basename(path))
    if not m or m.group(3) != project.version:
        out.append(f"The zip's name {os.path.basename(path)} does not carry version {project.version}.")
    try:
        with zipfile.ZipFile(path) as z:
            man = json.loads(z.read("manifest.json").decode("utf-8"))
    except (OSError, KeyError, ValueError, zipfile.BadZipFile) as e:
        return out + [f"The zip's manifest.json cannot be read: {e}"]
    if man.get("version_number") != project.version:
        out.append(f'The zip\'s manifest says version {man.get("version_number")}, tubekit.json says {project.version}.')
    if dll_version != project.version:
        out.append(f"The plugin says version {dll_version}, tubekit.json says {project.version}.")
    if man.get("retubed") != project.retubed_version:
        out.append(f'The zip\'s manifest asks for RETUBED {man.get("retubed")}, tubekit.json says {project.retubed_version}.')
    if man.get("github") != project.github:
        out.append(f'The zip\'s manifest names the repository {man.get("github")}, tubekit.json says {project.github}.')
    return out


def entries(project, dll):
    """[(name in the zip, path on disk)], in the zip's order"""
    out = [(os.path.basename(dll), dll)]
    for b in project.bundles:
        p = project.path(b)
        if not os.path.isfile(p):
            raise ToolError(f'tubekit.json "bundles": {b} was not found.')
        out.append((os.path.basename(p), p))
    if project.items:
        base = project.path(project.items)
        if not os.path.isdir(base):
            raise ToolError(f'tubekit.json "items": the folder {project.items} was not found.')
        top = os.path.basename(base.rstrip("\\/"))
        for dp, dns, fns in os.walk(base):
            dns.sort()
            for f in sorted(fns):
                p = os.path.join(dp, f)
                out.append((top + "/" + os.path.relpath(p, base).replace(os.sep, "/"), p))
    for f in project.package_files:
        p = project.path(f)
        if os.path.isdir(p):
            for dp, dns, fns in os.walk(p):
                dns.sort()
                for g in sorted(fns):
                    q = os.path.join(dp, g)
                    out.append((os.path.relpath(q, project.root).replace(os.sep, "/"), q))
        elif os.path.isfile(p):
            out.append((os.path.relpath(p, project.root).replace(os.sep, "/"), p))
        else:
            raise ToolError(f'tubekit.json "package" "files": {f} was not found.')
    seen = set()
    for n, _ in out:
        if n.lower() in seen:
            raise ToolError(f"The zip would hold {n} twice.")
        seen.add(n.lower())
    return out


def _sha(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def game_index(r):
    """(names, {sha256}) of the game's Managed DLLs and RETUBED's BepInEx core: files a mod never ships"""
    names, hashes = set(), set()
    m = r.managed()
    folders = [m] if m else []
    folders.append(os.path.join(r.bepinex, "core"))
    for d in folders:
        for f in os.listdir(d) if os.path.isdir(d) else []:
            p = os.path.join(d, f)
            if os.path.isfile(p):
                names.add(f.lower())
                if f.lower().endswith(".dll"):
                    hashes.add(_sha(p))
    content = os.path.join(r.game, "Content")
    if os.path.isdir(content):
        for f in os.listdir(content):
            names.add(f.lower())
    return names, hashes


def not_own(path):
    """the JSON key that marks a source as not the author's own, or None"""
    try:
        with open(path, encoding="utf-8-sig") as f:
            data = json.load(f)
    except (OSError, ValueError):
        return None
    stack = [data]
    while stack:
        x = stack.pop()
        if isinstance(x, dict):
            for k, v in x.items():
                if k.lower() in NOT_OWN_KEYS and v is False:
                    return k
                stack.append(v)
        elif isinstance(x, list):
            stack.extend(x)
    return None


def origin_problem(path):
    """why a folder with this converter marker (tubekit.origin.json) may not ship, or None"""
    try:
        with open(path, encoding="utf-8-sig") as f:
            rec = json.load(f)
    except (OSError, ValueError):
        return "the converter's marker cannot be read, so the content's origin is unknown. Convert it again."
    if not isinstance(rec, dict) or rec.get("shippable") is not True:
        reason = rec.get("reason") if isinstance(rec, dict) else None
        return (reason or "it was converted from content that is not the author's own.") + \
            " Convert it on the player's PC at first start instead."
    return None


def verify_items(project, say):
    """runs the converter's own check (python -m tubekit_py verify) on the item package -> problems"""
    if not project.items:
        return []
    folder = project.path(project.items)
    if not any(os.path.isfile(os.path.join(folder, n)) for n in ("items.json", "campaigns.json", "manifest.json")):
        return [f'items: the folder {project.items} holds no items.json or campaigns.json. tubekit.json\'s "items" names '
                'the folder of an item package, of a campaigns.json, or both. Put the files there, or set "items" to null '
                'and list single files in "bundles" or "package" "files"']
    py_dir = next((d for d in (os.path.join(os.path.dirname(TOOLS), "python"),) if os.path.isdir(os.path.join(d, "tubekit_py"))), None)
    if not py_dir:
        say("The item package was not checked: TubeKit's converter (python\\tubekit_py) is not beside these tools.")
        return []
    import subprocess
    import sys
    env = dict(os.environ, PYTHONPATH=py_dir, PYTHONIOENCODING="utf-8")
    p = subprocess.run([sys.executable, "-m", "tubekit_py", "verify", project.path(project.items)], capture_output=True,
                       encoding="utf-8", errors="replace", env=env, cwd=py_dir)
    text = (p.stdout + p.stderr).strip()
    if p.returncode == 0:
        return []
    if "ModuleNotFoundError" in text or "ImportError" in text:
        say("The item package was not checked: this Python lacks what the converter needs. Use RETUBED's Python.")
        return []
    fails = [ln.strip()[5:] for ln in text.splitlines() if ln.strip().startswith("FAIL ")]
    return [f"items: {x}" for x in fails] or [f"items: the converter's check failed: {text.splitlines()[-1] if text else p.returncode}"]


def check_files(project, files, r, dll):
    """problems with the files that would go in the zip"""
    out = []
    names, hashes = game_index(r) if r.managed() else (set(), set())
    total = 0
    if len(files) + 1 > MAX_FILES:
        out.append(f"The zip would hold {len(files) + 1} files. The Mods page takes at most {MAX_FILES}.")
    for n, p in files:
        segs = n.split("/")
        low = n.lower()
        base = segs[-1].lower()
        if any(s in ("", ".", "..") or ":" in s for s in segs) or os.path.isabs(n):
            out.append(f"{n}: the path leaves the mod's folder.")
            continue
        if is_link(p) or any(is_link(os.path.join(project.root, *segs[:i + 1])) for i in range(len(segs) - 1)):
            out.append(f"{n}: a link. Ship the file itself.")
            continue
        try:
            rel = os.path.relpath(os.path.realpath(p), os.path.realpath(project.root))
        except ValueError:
            rel = ".."
        if rel.startswith("..") and os.path.normcase(p) != os.path.normcase(dll):
            out.append(f"{n}: the file is outside the mod's folder.")
        if any(s.lower() in LEFTOVER_DIRS for s in segs[:-1]) or low.startswith("cache/"):
            out.append(f"{n}: build leftovers and cache files never ship.")
            continue
        if is_sheet_file(p):
            out.append(f"{n}: a template sheet. It describes your own game, so it never ships.")
            continue
        if is_hand_file(p):
            out.append(f"{n}: a hand sheet file. It describes your own game, so it never ships.")
            continue
        if is_item_sheet_file(p):
            out.append(f"{n}: an item sheet file. It describes your own game and holds its art, so it never ships.")
            continue
        if base.endswith(LEFTOVER_EXT) or base in ("thumbs.db", ".ds_store", "desktop.ini"):
            out.append(f"{n}: a build leftover. Take it out of the package.")
            continue
        if base in BEPINEX_FILES or base in GAME_FILES or base.startswith("porttest"):
            out.append(f"{n}: a file of the game, of BepInEx, of RETUBED, or TubeKit itself. A mod never ships those.")
            continue
        if os.path.normcase(p) != os.path.normcase(dll) and base in names:
            out.append(f"{n}: has the name of a file of the game or of BepInEx. A mod never ships those.")
            continue
        size = os.path.getsize(p)
        total += size
        if size > MAX_ONE:
            out.append(f"{n}: {size / 1e6:.0f} MB. The Mods page takes at most 512 MB a file.")
        if base.endswith(".dll") and hashes and _sha(p) in hashes:
            out.append(f"{n}: a copy of a file of the game or of BepInEx. A mod never ships those.")
        if base == "tubekit.origin.json":
            why = origin_problem(p)
            if why:
                out.append(f"{n}: {why}")
                continue
        if base.endswith(".json"):
            k = not_own(p)
            if k:
                out.append(f'{n}: "{k}" is false: it was converted from content that is not the author\'s own. '
                           "Convert it on the player's PC at first start instead.")
    if total > MAX_TOTAL:
        out.append(f"The zip would unpack to {total / 1e6:.0f} MB. The Mods page takes at most 1 GB.")
    return out, total


def check_dll(project, dll, r, tubekit_version, built_against):
    """problems with the release DLL"""
    out = []
    newest = project.newest_source()
    if newest and os.path.getmtime(dll) < os.path.getmtime(newest):
        out.append(f"{os.path.basename(dll)} is older than {os.path.relpath(newest, project.root)}. Build it again.")
    info = dllmeta.read(dll, r)
    if info.get("configuration") != "Release":
        out.append(f"{os.path.basename(dll)} is not the release build. Package builds it with --release.")
    if any(nm.startswith("SelfTest") for _, nm in info["types"]) or \
            any(ns == "TubeKit" and nm in ("SelfTestRun", "SelfTestOptions") for ns, nm in info["typerefs"]):
        out.append(f"{os.path.basename(dll)} holds the self-test. Keep suites in SelfTest*.cs files, which the release "
                   "build leaves out.")
    plugins = [p for p in info["plugins"]]
    if not plugins:
        out.append(f"{os.path.basename(dll)} has no [BepInPlugin]. BepInEx would not load it.")
        return out, info
    if len(plugins) > 1:
        out.append(f"{os.path.basename(dll)} has {len(plugins)} [BepInPlugin] classes. Keep one per mod.")
    pl = plugins[0]
    if pl["guid"] != project.guid:
        out.append(f'The plugin\'s GUID is {pl["guid"]}, tubekit.json says {project.guid}.')
    if not (pl["name"] or "").strip():
        out.append("The plugin has no name in [BepInPlugin].")
    if pl["version"] != project.version or (info.get("info_version") and info["info_version"] != project.version):
        out.append(f'The DLL is version {pl["version"]}, tubekit.json says {project.version}. Build it again.')
    if not (info.get("company") or "").strip():
        out.append("The DLL names no author (AssemblyCompany). The Mods page shows it.")
    if not (info.get("description") or "").strip():
        out.append("The DLL has no description (AssemblyDescription). The Mods page shows it.")
    uses_tubekit = any(n == "TubeKit" for n, _ in info["references"])
    dep = next((d for d in pl["deps"] if d[0] == TUBEKIT_GUID), None)
    if uses_tubekit and not dep:
        out.append(f'The plugin uses TubeKit but has no [BepInDependency("{TUBEKIT_GUID}", "{project.tubekit}")]. '
                   "Without it BepInEx may load the mod before TubeKit, or without it.")
    elif dep:
        if not dep[1]:
            out.append(f'[BepInDependency("{TUBEKIT_GUID}")] has no minimum version. Give "{project.tubekit}".')
        elif dep[1] != project.tubekit:
            out.append(f'[BepInDependency] asks for TubeKit {dep[1]}, tubekit.json says {project.tubekit}.')
        if dep[1] and built_against and version_tuple(dep[1]) > version_tuple(built_against):
            out.append(f"The mod asks for TubeKit {dep[1]} but was built against TubeKit {built_against}.")
    if tubekit_version and built_against and version_tuple(tubekit_version) > version_tuple(built_against):
        out.append(f'tubekit.json asks for TubeKit {tubekit_version}, newer than the TubeKit it was built against '
                   f"({built_against}).")
    if info["first_game"]:
        out.append("The DLL uses the first game's code (FistVR). It cannot run in H3VR2.")
    return out, info


def write_zip(path, project, files):
    part = path + ".part"
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with zipfile.ZipFile(part, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        def put(name, data):
            info = zipfile.ZipInfo(name, STAMP)
            info.compress_type = zipfile.ZIP_DEFLATED
            info.external_attr = 0o644 << 16
            info.create_system = 0
            z.writestr(info, data)
        put("manifest.json", manifest(project).encode("utf-8"))
        for n, p in files:
            with open(p, "rb") as f:
                put(n, f.read())
    os.replace(part, path)


def try_install(zip_path, project, r, tubekit_dll, display):
    """installs the zip with RETUBED's own mod manager into a temporary folder -> (problems, what it said) or None
    when this RETUBED has no mod manager"""
    modman = r.modman()
    if modman is None:
        return None
    problems = []
    m = modman.THUNDERSTORE_NAME.match(os.path.splitext(os.path.basename(zip_path))[0])
    if not m or (m.group("author"), m.group("name"), m.group("version")) != (project.namespace, project.package_name, project.version):
        problems.append(f"The Mods page reads {os.path.basename(zip_path)} differently: {m.groupdict() if m else 'not as Author-Name-Version'}.")
    tmp = tempfile.mkdtemp(prefix="tubekit_pkg_")
    try:
        data = os.path.join(tmp, "recompdata")
        bep = os.path.join(data, "mods", "BepInEx")
        for sub in ("core", "plugins", "patchers", "config"):
            os.makedirs(os.path.join(bep, sub))
        tk_dest = os.path.join(bep, "plugins", "H3VR2-TubeKit")
        os.makedirs(tk_dest)
        shutil.copy2(tubekit_dll, tk_dest)
        res = modman.install(data, zip_path)
        lines = list(res.get("lines") or [])
        if not res.get("ok"):
            problems.append("The Mods page refuses the zip: " + " ".join(lines))
            return problems, lines
        rows = [x for x in modman.list_mods(data) if x.get("kind") == "bepinex" and x.get("guid") == project.guid]
        if len(rows) != 1:
            problems.append(f"The Mods page lists {len(rows)} entries for {project.guid} after the install, not 1.")
            return problems, lines
        row = rows[0]
        if row.get("name") != display:
            problems.append(f'The Mods page shows the name "{row.get("name")}", not "{display}".')
        if row.get("version") != project.version:
            problems.append(f'The Mods page shows version {row.get("version")}, not {project.version}.')
        if row.get("author") != project.author:
            problems.append(f'The Mods page shows the author "{row.get("author")}", not "{project.author}".')
        if not (row.get("description") or "").strip():
            problems.append("The Mods page shows no description.")
        if row.get("problems"):
            problems.append("The Mods page marks the mod: " + " ".join(row["problems"]))
        folder = os.path.join(bep, "plugins", f"{project.namespace}-{project.package_name}")
        if not os.path.isfile(os.path.join(folder, project.assembly + ".dll")):
            problems.append(f"The Mods page did not install {project.assembly}.dll into plugins\\{project.namespace}-{project.package_name}.")
        lines.append(f"listed as {row.get('name')} {row.get('version')} by {row.get('author')}, {row.get('file_count')} files")
        return problems, lines
    finally:
        rmtree(tmp)


def package(project, r, out_dir=None, build=True, tubekit=None, say=print):
    """builds the release, makes the zip, and checks it -> the zip's path. Raises ToolError listing every problem"""
    project.check()
    probs = []
    if not NAME_PART.match(project.namespace or ""):
        probs.append(f'The namespace "{project.namespace}" (by default the author) breaks the Mods page\'s rule: '
                     "letters, digits, and underscores.")
    if not VERSION_RX.match(project.version or ""):
        probs.append(f'The version "{project.version}" must be x.y.z.')
    if probs:
        raise ToolError("\n".join(probs))
    tk_dll = rt.tubekit_dll(r, tubekit)
    if build:
        dll = modbuild.build(project, r, release=True, tubekit=tk_dll, say=say)
    else:
        dll = project.dll(release=True)
        if not os.path.isfile(dll):
            raise ToolError(f"No release build at {dll}. Run the build with --release first.")
    tk_info = dllmeta.read(tk_dll, r)
    built_against = next((p["version"] for p in tk_info["plugins"] if p["guid"] == TUBEKIT_GUID), None)
    dll_problems, info = check_dll(project, dll, r, project.tubekit, built_against)
    files = entries(project, dll)
    file_problems, total = check_files(project, files, r, dll)
    problems = dll_problems + file_problems
    if not file_problems:
        problems += verify_items(project, say)
    if problems:
        raise ToolError("\n".join(problems) + f"\nNot packaged: {len(problems)} problem(s).")
    out_dir = os.path.abspath(out_dir or project.path("dist"))
    path = os.path.join(out_dir, zip_name(project))
    write_zip(path, project, files)
    bad = check_zip(path, project, (info["plugins"][0]["version"] if info.get("plugins") else None))
    if bad:
        os.replace(path, path + ".refused")
        raise ToolError("\n".join(bad) + f"\nNot packaged. The zip is kept as {path}.refused.")
    if total > WARN_TOTAL:
        say(f"The mod unpacks to {total / 1e6:.0f} MB. Players download all of it: keep it small where you can.")
    display = project.package_name.replace("_", " ")
    checked = try_install(path, project, r, tk_dll, display)
    if checked is None:
        say(f"This RETUBED has no Mods page code ({r.root}\\app\\converter\\recomp\\release\\modman.py), so the zip "
            "was not installed as a test. Update RETUBED to 0.2.14 or later for that check.")
    else:
        bad, lines = checked
        if bad:
            os.replace(path, path + ".refused")
            raise ToolError("\n".join(bad) + f"\nNot packaged: the Mods page would not list it right. The zip is kept as {path}.refused.")
        for ln in lines:
            say("  Mods page: " + ln)
    with zipfile.ZipFile(path) as z:
        n = len(z.infolist())
    say(f"{path}: {n} files, {total / 1e6:.2f} MB unpacked, {os.path.getsize(path) / 1e6:.2f} MB")
    return path
