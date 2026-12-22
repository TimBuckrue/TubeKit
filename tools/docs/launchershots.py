"""The launcher's pictures of TubeKit 4 Weenies (shots.py launcher): RETUBED's own window, RETUBED.exe --auto, on a data
folder of the shot's own, brought to the state its page's step describes by RETUBED's own tools. Nothing is staged by
hand, and nothing outside tests\\_out\\docshots\\launcher is written: never the RETUBED folder's own recompdata, never a
player's install or saves.

For each launcher shot, tests\\_out\\docshots\\launcher\\<id>\\:
  data\\        a fresh data folder (RETUBED.exe --data), made again at every run
  shots\\       what the window's --shots leaves: <picture>.png
and, shared by the shots, tests\\_out\\docshots\\launcher\\_inputs\\:
  bepinex\\     BepInEx's pinned zip, taken from RETUBED's own download cache (read only) or kept from the first
                download, so `mods on` downloads it at most once
  tubekit\\     TubeKit's players' zip, made for the run by tubekit.py kit-package (or --tubekit-zip)
  railkit\\     the Rail Kit zip with "github": "yourname/RailKit" in its manifest, for the update shot
  github\\      GitHub as files for modupdate.py's FileNet (RETUBED_MOD_UPDATE_FAKE): routes.json, the latest release's
                answer, and its asset
  feed.json     an empty list of RETUBED releases (RETUBED_UPDATE_FEED), so a shot never looks for a newer RETUBED

A launcher shot's setup (tools\\docs\\shots.json):
  "auto":    RETUBED.exe's --auto steps. {tubekit_zip} and {railkit_zip} are put in for the files
  "picture": the launcher's picture name (Retubed.cs Shot)
  "stage":   the data folder's state before the window opens, made with gui.py (app\\converter\\recomp\\release):
             "updates": "on"|"off"         gui.py set --updates: Check for updates automatically
             "mods": "on"|"off"            gui.py mods on: BepInEx unpacked and mods on (off: nothing done)
             "install": [file, ...]        gui.py mods install: {tubekit_zip}, {railkit_zip}, {railkit_github_zip}
             "auto_update": "on"|"off"     gui.py mods auto: Update mods automatically
             "github": "owner/repo x.y.z"  that repository's latest release is x.y.z on the faked GitHub, with one
                                           asset of the Rail Kit zip at that version (RETUBED_MOD_UPDATE_FAKE)
"""
import hashlib
import io
import json
import os
import re
import shutil
import subprocess
import sys
import urllib.request
import zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
WORK = os.path.join(ROOT, "tests", "_out", "docshots", "launcher")
INPUTS = os.path.join(WORK, "_inputs")
TUBEKIT_PY = os.path.join(ROOT, "tools", "tubekit.py")
TUBEKIT_DLL = os.path.join(ROOT, "build", "TubeKit.dll")
RAILKIT_ZIP = os.path.join(ROOT, "unity", "DevProject", "TubeKitBuild", "RailKit", "dist", "yourname-Rail_Kit-1.0.0.zip")
UNITY_SHOTS = r"python tools\docs\shots.py unity --run"
STAMP = (2026, 1, 1, 0, 0, 0)
STAGE_KEYS = {"updates", "mods", "install", "auto_update", "github"}
FILES = ("{tubekit_zip}", "{railkit_zip}", "{railkit_github_zip}")
API_LATEST = "https://api.github.com/repos/{repo}/releases/latest"


class Stop(Exception):
    """a shot cannot be staged: the message says why and what to do"""


def setup_problems(s):
    """a launcher shot's setup -> [problem]"""
    out = []
    if not s.get("auto"):
        out.append("setup.auto holds RETUBED.exe's --auto steps")
    if not s.get("picture"):
        out.append("setup.picture names the launcher's picture")
    for p in re.findall(r"\{[a-z_]+\}", s.get("auto", "")):
        if p not in FILES[:2]:
            out.append(f"setup.auto: {p} is not one of {{tubekit_zip}}, {{railkit_zip}}")
    st = s.get("stage")
    if not isinstance(st, dict):
        return out + ['setup.stage is the data folder\'s state: {"updates": "on"|"off", ...} (tools\\docs\\launchershots.py)']
    for k, v in st.items():
        if k not in STAGE_KEYS:
            out.append(f"setup.stage.{k} is not one of " + ", ".join(sorted(STAGE_KEYS)))
        elif k in ("updates", "mods", "auto_update") and v not in ("on", "off"):
            out.append(f'setup.stage.{k} is "on" or "off"')
        elif k == "install" and not (isinstance(v, list) and v and all(x in FILES for x in v)):
            out.append("setup.stage.install lists " + ", ".join(FILES))
        elif k == "github" and not (isinstance(v, str) and re.match(r"^[\w.-]+/[\w.-]+ \d+\.\d+\.\d+$", v)):
            out.append('setup.stage.github is "owner/repo x.y.z"')
    if "updates" not in st:
        out.append('setup.stage.updates is needed: "on" or "off" (the window asks the question otherwise)')
    if (st.get("install") or st.get("auto_update") or st.get("github")) and st.get("mods") != "on":
        out.append('setup.stage.install, auto_update, and github need "mods": "on"')
    return out


def needs(shot):
    """the input files the shot uses -> set of {tubekit_zip}, {railkit_zip}, {railkit_github_zip}"""
    used = set(re.findall(r"\{[a-z_]+\}", shot["setup"].get("auto", "")))
    used |= set((shot["setup"].get("stage") or {}).get("install") or [])
    if (shot["setup"].get("stage") or {}).get("github"):
        used.add("{railkit_github_zip}")
    return used & set(FILES)


# ---- RETUBED ---------------------------------------------------------------------------------------------------------

def python_of(retubed):
    return os.path.join(retubed, "app", "python", "python.exe")


def gui_of(retubed):
    return os.path.join(retubed, "app", "converter", "recomp", "release", "gui.py")


def game_running(processes=None, image_path=None, isdir=os.path.isdir):
    """[path] of every RETUBED game that runs (RETUBED.exe with RETUBED_Data beside it, as headset.py game_running
    tells the game from the window): the window refuses to install mods while one does"""
    if processes is None:
        sys.path.insert(0, os.path.join(ROOT, "tools"))
        from tk import winproc
        processes, image_path = winproc.processes, winproc.image_path
    out = []
    for pid, _, exe in processes():
        if exe.lower() != "retubed.exe":
            continue
        p = image_path(pid)
        if p and isdir(os.path.join(os.path.dirname(p), "RETUBED_Data")):
            out.append(p)
    return out


def gui(retubed, data, args, run=None):
    """one gui.py command on the data folder -> its result object. Raises Stop when it is not ok"""
    cmd = [python_of(retubed), "-E", "-s", gui_of(retubed)] + list(args) + ["--data", data]
    if run is None:
        p = subprocess.run(cmd, stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True, encoding="utf-8", errors="replace")
        code, out = p.returncode, p.stdout
    else:
        code, out = run(cmd)
    res = None
    for ln in out.splitlines():
        try:
            o = json.loads(ln)
        except ValueError:
            continue
        if isinstance(o, dict) and o.get("e") == "result":
            res = o
    if code != 0 or not res or not res.get("ok"):
        said = " ".join((res or {}).get("lines") or []) or out.strip()[-400:]
        raise Stop(f"gui.py {' '.join(args)} failed (exit status {code}): {said}")
    return res


def bepinex_zip(retubed):
    """the pinned BepInEx zip already on this PC: the shots' own copy, else RETUBED's download cache (read only)"""
    for folder in (os.path.join(INPUTS, "bepinex"), os.path.join(retubed, "recompdata", "cache", "downloads")):
        found = sorted(f for f in (os.listdir(folder) if os.path.isdir(folder) else [])
                       if f.startswith("BepInEx_") and f.endswith(".zip"))
        if found:
            return os.path.join(folder, found[-1])
    return None


def keep_bepinex(data):
    """after a first download into a shot's data folder: the zip kept for the next shots"""
    folder = os.path.join(data, "cache", "downloads")
    for f in os.listdir(folder) if os.path.isdir(folder) else []:
        if f.startswith("BepInEx_") and f.endswith(".zip"):
            os.makedirs(os.path.join(INPUTS, "bepinex"), exist_ok=True)
            shutil.copy2(os.path.join(folder, f), os.path.join(INPUTS, "bepinex", f))


def file_url(path):
    return "file:" + urllib.request.pathname2url(os.path.abspath(path))


# ---- the files the shots install ----------------------------------------------------------------------------------

def tubekit_zip(given=None, tubekit_dll=None, retubed=None, run=None):
    """TubeKit's players' zip: --tubekit-zip, else made now by tubekit.py kit-package from --tubekit (default
    build\\TubeKit.dll) into _inputs\\tubekit"""
    if given:
        if not os.path.isfile(given):
            raise Stop(f"--tubekit-zip {given} is not there.")
        return os.path.abspath(given)
    dll = os.path.abspath(tubekit_dll or TUBEKIT_DLL)
    if not os.path.isfile(dll):
        raise Stop(f"{dll} is not there: build TubeKit first (python tools\\build.py), or give --tubekit or --tubekit-zip.")
    out = os.path.join(INPUTS, "tubekit")
    if os.path.isdir(out):
        shutil.rmtree(out)
    os.makedirs(out)
    cmd = [sys.executable, TUBEKIT_PY, "kit-package", "--tubekit", dll, "--out", out] + (["--retubed", retubed] if retubed else [])
    code = (run or (lambda c: subprocess.run(c).returncode))(cmd)
    found = [f for f in os.listdir(out) if re.match(r"^H3VR2-TubeKit-\d+\.\d+\.\d+\.zip$", f)]
    if code or len(found) != 1:
        raise Stop(f"tubekit.py kit-package did not make TubeKit's zip in {out} (exit status {code}).")
    return os.path.join(out, found[0])


def railkit_zip(given=None):
    """the docs project's Make Zip output (the Unity shots make it), or --railkit-zip"""
    path = os.path.abspath(given) if given else RAILKIT_ZIP
    if not os.path.isfile(path):
        if given:
            raise Stop(f"--railkit-zip {given} is not there.")
        raise Stop(f"{os.path.relpath(path, ROOT)} is not there: it is the Make Zip output of the docs project, made by "
                   f"the Unity shots ({UNITY_SHOTS}). Run them first, or give --railkit-zip.")
    return path


def rewrite_zip(src, dst, change):
    """a copy of the zip with its manifest.json changed by change(doc) -> dst. The other entries as they are, in the
    same order, stamped as tubekit.py package stamps them"""
    with zipfile.ZipFile(src) as z:
        entries = [(i.filename, z.read(i.filename)) for i in z.infolist() if not i.is_dir()]
    out = []
    for name, blob in entries:
        if name == "manifest.json":
            doc = json.loads(blob.decode("utf-8"))
            change(doc)
            blob = (json.dumps(doc, indent=2) + "\n").encode("utf-8")
        out.append((name, blob))
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    with zipfile.ZipFile(dst, "w", zipfile.ZIP_DEFLATED) as z:
        for name, blob in out:
            info = zipfile.ZipInfo(name, STAMP)
            info.compress_type = zipfile.ZIP_DEFLATED
            z.writestr(info, blob)
    return dst


def with_github(doc, repo, version=None):
    """the manifest as tubekit.py package writes it when tubekit.json has "github" (tools\\tk\\package.py manifest):
    "github" after "dependencies", before "retubed"""
    new = {}
    for k, v in doc.items():
        if k in ("github", "retubed"):
            continue
        new[k] = v if not (k == "version_number" and version) else version
    new["github"] = repo
    if "retubed" in doc:
        new["retubed"] = doc["retubed"]
    doc.clear()
    doc.update(new)


def railkit_github_zip(src, repo):
    """the Rail Kit zip with "github": repo in its manifest, in _inputs\\railkit (the docs project's profile has no
    GitHub field at its Make Zip shot)"""
    dst = os.path.join(INPUTS, "railkit", os.path.basename(src))
    return rewrite_zip(src, dst, lambda d: with_github(d, repo))


def fake_github(installed_zip, repo, version):
    """GitHub as files (modupdate.py FileNet): routes.json answering the repository's latest release with tag
    v<version> and one asset, the installed zip at that version under <Author>-<Name>-<version>.zip, with its size and
    SHA-256 digest -> routes.json's path"""
    folder = os.path.join(INPUTS, "github")
    if os.path.isdir(folder):
        shutil.rmtree(folder)
    os.makedirs(folder)
    m = re.match(r"^(.+)-(\d+\.\d+\.\d+)\.zip$", os.path.basename(installed_zip))
    if not m:
        raise Stop(f"{installed_zip} is not named <Author>-<Name>-<version>.zip.")
    name = f"{m.group(1)}-{version}.zip"
    asset = rewrite_zip(installed_zip, os.path.join(folder, name), lambda d: with_github(d, repo, version))
    with open(asset, "rb") as f:
        blob = f.read()
    tag = "v" + version
    url = f"https://github.com/{repo}/releases/download/{tag}/{name}"
    release = {"tag_name": tag, "draft": False, "prerelease": False, "name": tag,
               "body": f"Version {version}.", "html_url": f"https://github.com/{repo}/releases/tag/{tag}",
               "published_at": "2026-12-20T10:00:00Z",
               "assets": [{"name": name, "size": len(blob), "digest": "sha256:" + hashlib.sha256(blob).hexdigest(),
                           "browser_download_url": url}]}
    with open(os.path.join(folder, "latest.json"), "w", encoding="utf-8") as f:
        json.dump(release, f, indent=1)
    routes = {API_LATEST.format(repo=repo): [200, {"ETag": '"' + hashlib.sha256(blob).hexdigest()[:12] + '"'}, "latest.json"],
              url: [200, {}, name]}
    path = os.path.join(folder, "routes.json")
    with open(path, "w", encoding="utf-8") as f:
        json.dump(routes, f, indent=1)
    return path


def empty_feed():
    """an empty list of RETUBED releases: the window's look for a newer RETUBED finds none, offline"""
    os.makedirs(INPUTS, exist_ok=True)
    path = os.path.join(INPUTS, "feed.json")
    with open(path, "w", encoding="utf-8") as f:
        f.write("[]\n")
    return path


# ---- one shot --------------------------------------------------------------------------------------------------------

def stage(shot, retubed, files, gui_run=None, say=print):
    """the shot's data folder, made fresh and brought to its stage -> (command, environment, shots folder)"""
    s = shot["setup"]
    st = s.get("stage") or {}
    top = os.path.join(WORK, shot["id"])
    if os.path.isdir(top):
        shutil.rmtree(top)
    data, shots = os.path.join(top, "data"), os.path.join(top, "shots")
    os.makedirs(data)
    os.makedirs(shots)

    def step(*args):
        say("  gui.py " + " ".join(args))
        return gui(retubed, data, args, gui_run)

    step("set", "--updates", st["updates"])
    if st.get("mods") == "on":
        src = bepinex_zip(retubed)
        step("mods", "on", *(["--source", src] if src else []))
        if not src:
            keep_bepinex(data)
    if st.get("install"):
        step("mods", "install", *[files[f] for f in st["install"]])
    if st.get("auto_update"):
        step("mods", "auto", st["auto_update"])
    stale = os.path.join(data, "mods", "updates.json")
    if os.path.isfile(stale):
        os.remove(stale)
    env = dict(os.environ)
    env.pop("RETUBED_MOD_UPDATE_FAKE", None)
    env["RETUBED_UPDATE_FEED"] = file_url(files["feed"])
    if st.get("github"):
        repo, version = st["github"].split()
        env["RETUBED_MOD_UPDATE_FAKE"] = fake_github(files["{railkit_github_zip}"], repo, version)
    auto = s["auto"]
    for k in FILES[:2]:
        if k in auto:
            auto = auto.replace(k, files[k])
    cmd = [os.path.join(retubed, "RETUBED.exe"), "--data", data, "--auto", auto, "--shots", shots]
    return cmd, env, shots


def inputs(shots, retubed, tubekit_zip_given=None, tubekit_dll=None, railkit_zip_given=None, run=None):
    """the files the shots use, made or found once -> {placeholder: path, "feed": path}"""
    used = set()
    for s in shots:
        used |= needs(s)
    files = {"feed": empty_feed()}
    if "{tubekit_zip}" in used:
        files["{tubekit_zip}"] = tubekit_zip(tubekit_zip_given, tubekit_dll, retubed, run)
    if used & {"{railkit_zip}", "{railkit_github_zip}"}:
        files["{railkit_zip}"] = railkit_zip(railkit_zip_given)
    if "{railkit_github_zip}" in used:
        repo = next((s["setup"]["stage"]["github"].split()[0] for s in shots if (s["setup"].get("stage") or {}).get("github")),
                    "yourname/RailKit")
        files["{railkit_github_zip}"] = railkit_github_zip(files["{railkit_zip}"], repo)
    return files
