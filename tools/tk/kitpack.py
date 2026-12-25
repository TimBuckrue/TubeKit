"""TubeKit's own plugin folder, as players get it: one layout for the test runner's staging, for installing a build of
TubeKit from its repository into RETUBED, and for TubeKit's players' zip.

    H3VR2-TubeKit\\
      TubeKit.dll
      python\\tk_run.py                                   the Tasks module's Python runner
      python\\tubekit_py\\...                             the converter
      python\\tubekit_py\\data\\h3vr_spawner_folders.json  copied from src\\Vendo (the source file stays there)
      tools\\tubekit.py, tools\\tk\\, tools\\gameapi\\, tools\\README.md
      template\\                                        the project template (tubekit.py new copies it)
      docs\\LLM.md, docs\\QUICKSTART.md, docs\\recipes\\  the guides an LLM and a beginner read first
      docs\\weenies\\                                    TubeKit 4 Weenies, its pages and pictures (TubeKit > Documentation)
      unity\\com.retubed.tubekit\\                       TubeKit for Unity, with its .meta files (tubekit.py unity-new
                                                       names it from a new Unity project)
      README.md, LICENSE
      New Unity Project.cmd                             double-click: asks for a folder and a name, runs unity-new
      Update Unity Project.cmd                          double-click: asks for a project's folder, runs unity-update
"""
import os
import re
import shutil
import zipfile

from .common import ToolError, rmtree
from .hands import ignore_hand_files
from .itemsheet import ignore_item_sheet_files
from .templates import ignore_sheets

TOOLS = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
REPO = os.path.dirname(TOOLS)
FOLDER = "H3VR2-TubeKit"
DATA_FILES = [(os.path.join("src", "Vendo", "h3vr_spawner_folders.json"),
               os.path.join("python", "tubekit_py", "data", "h3vr_spawner_folders.json")),
              # the hand's joint names, which the item package reader takes from the one list
              (os.path.join("src", "Items", "Backend", "Hands", "HandJoints.cs"),
               os.path.join("python", "tubekit_py", "data", "HandJoints.cs"))]
# every guide an author reads, TubeKit 4 Weenies (weenies, its pages and img) among them. Not the design files and the
# research notes, which are for TubeKit's own developers. The weenies pages link into docs and to README.md, so those
# stay beside them as in the repository
DOCS = ("README.md", "LLM.md", "QUICKSTART.md", "UNITY.md", "FROM_MEATKIT.md", "ITEM_PACKAGE.md", "LEVEL_PACKAGE.md", "CAMPAIGNS.md", "SOUNDS.md","TEMPLATE_SHEET.md", "HAND_SHEET.md", "ITEM_SHEET.md", "PORTING_H3VR.md",
        "GAMEAPI.md", "EXAMPLES.md", "CHANGES.md", "DEVELOPING.md", "recipes", "reference", "schemas", "weenies")
UNITY_PACKAGE = "com.retubed.tubekit"


def _skip(*patterns):
    """shutil.copytree's ignore: the patterns, and every template sheet, hand sheet file, item sheet file, and their pages (a sheet
    describes the player's own game and never ships)"""
    pat = shutil.ignore_patterns(*patterns)
    return lambda folder, names: set(pat(folder, names)) | ignore_sheets(folder, names) | ignore_hand_files(folder, names) | ignore_item_sheet_files(folder, names)


SKIP = _skip("__pycache__", "*.pyc", "tests", "_out")
# the weenies' files for writers (_style.md, _template.md) stay in the repository
DOCS_SKIP = _skip("__pycache__", "*.pyc", "tests", "_out", "_*.md")
UNITY_SKIP = _skip("__pycache__", "*.pyc", "*.tmp", ".DS_Store", "Thumbs.db")
STAMP = (2026, 1, 1, 0, 0, 0)


def drop_unshown(folder):
    """removes the pictures in folder\\img that no page in folder shows: those taken for pages not written yet -> the
    names removed"""
    img = os.path.join(folder, "img")
    if not os.path.isdir(img):
        return []
    shown = set()
    for f in os.listdir(folder):
        if f.endswith(".md"):
            with open(os.path.join(folder, f), encoding="utf-8") as fh:
                shown.update(re.findall(r"\]\(img/([^)\s#]+)", fh.read()))
    gone = []
    for f in sorted(os.listdir(img)):
        if f not in shown:
            os.remove(os.path.join(img, f))
            gone.append(f)
    return gone


def is_repo(repo=REPO):
    return os.path.isfile(os.path.join(repo, "src", "Core", "TubeKitInfo.cs")) and os.path.isdir(os.path.join(repo, "python"))


def version(repo=REPO):
    with open(os.path.join(repo, "src", "Core", "TubeKitInfo.cs"), encoding="utf-8") as f:
        m = re.search(r'Version\s*=\s*"(\d+\.\d+\.\d+)"', f.read())
    if not m:
        raise ToolError("src\\Core\\TubeKitInfo.cs: no Version = \"x.y.z\" in it.")
    return m.group(1)


def add_python(dest, repo=REPO):
    """TubeKit's python folder and its data files into a TubeKit plugin folder"""
    src = os.path.join(repo, "python")
    target = os.path.join(dest, "python")
    if os.path.isdir(target):
        rmtree(target)
    shutil.copytree(src, target, ignore=SKIP)
    for rel_src, rel_dst in DATA_FILES:
        p = os.path.join(repo, rel_src)
        if os.path.isfile(p):
            os.makedirs(os.path.dirname(os.path.join(dest, rel_dst)), exist_ok=True)
            shutil.copy2(p, os.path.join(dest, rel_dst))


def add_unity(dest, repo=REPO):
    """TubeKit for Unity, unity\\com.retubed.tubekit with its .meta files, into a TubeKit plugin folder. Never the
    development project, the compile check, or its outputs (unity\\DevProject, unity\\_check, unity\\check_compile.py)"""
    src = os.path.join(repo, "unity", UNITY_PACKAGE)
    if not os.path.isfile(os.path.join(src, "package.json")):
        return
    shutil.copytree(src, os.path.join(dest, "unity", UNITY_PACKAGE), ignore=UNITY_SKIP)


def layout(dll, dest, repo=REPO, tools=True):
    """a TubeKit plugin folder at dest from a TubeKit.dll and the repository -> dest"""
    if not os.path.isfile(dll):
        raise ToolError(f"{dll} was not found. Build TubeKit first.", 2)
    if not is_repo(repo):
        raise ToolError(f"{repo} is not TubeKit's repository (no src\\Core and python folders).", 2)
    rmtree(dest)
    os.makedirs(dest)
    shutil.copy2(dll, os.path.join(dest, "TubeKit.dll"))
    add_python(dest, repo)
    if tools:
        t = os.path.join(dest, "tools")
        os.makedirs(t)
        shutil.copy2(os.path.join(TOOLS, "tubekit.py"), t)
        shutil.copy2(os.path.join(TOOLS, "README.md"), t)
        shutil.copytree(os.path.join(TOOLS, "tk"), os.path.join(t, "tk"), ignore=SKIP)
        if os.path.isdir(os.path.join(TOOLS, "gameapi")):
            shutil.copytree(os.path.join(TOOLS, "gameapi"), os.path.join(t, "gameapi"), ignore=SKIP)
        template = os.path.join(repo, "template")
        if os.path.isdir(template):
            shutil.copytree(template, os.path.join(dest, "template"),
                            ignore=_skip("obj", "build", "dist", "bin", "selftest_out", "__pycache__"))
        add_unity(dest, repo)
        docs = os.path.join(repo, "docs")
        for rel in DOCS:
            src = os.path.join(docs, rel)
            if os.path.isfile(src):
                if ignore_sheets(docs, [rel]) or ignore_hand_files(docs, [rel]) or ignore_item_sheet_files(docs, [rel]):
                    continue
                os.makedirs(os.path.join(dest, "docs"), exist_ok=True)
                shutil.copy2(src, os.path.join(dest, "docs", rel))
            elif os.path.isdir(src):
                shutil.copytree(src, os.path.join(dest, "docs", rel), ignore=DOCS_SKIP)
                if rel == "weenies":
                    drop_unshown(os.path.join(dest, "docs", rel))
    for n in ("README.md", "LICENSE", "New Unity Project.cmd", "Update Unity Project.cmd"):
        if os.path.isfile(os.path.join(repo, n)):
            shutil.copy2(os.path.join(repo, n), dest)
    return dest


def install(dll, r, repo=REPO, say=print):
    """TubeKit from the repository into RETUBED's plugins\\H3VR2-TubeKit -> the folder"""
    if not os.path.isfile(os.path.join(r.bepinex, "core", "BepInEx.dll")):
        raise ToolError(f"BepInEx is not in {r.root}. Turn mods on in RETUBED's Mods page, then try again.", 2)
    r.refuse_while_running("install TubeKit")
    dest = os.path.join(r.plugins, FOLDER)
    others = [os.path.dirname(p) for p in _find(r.plugins, "TubeKit.dll")
              if os.path.normcase(os.path.dirname(p)) != os.path.normcase(dest)]
    if others:
        raise ToolError("Another copy of TubeKit is installed (" + ", ".join(others) + "). Uninstall it on the Mods page first.", 2)
    layout(dll, dest, repo)
    say(f"TubeKit installed in {dest}")
    return dest


def _find(root, name):
    out = []
    for dp, dns, fns in os.walk(root):
        if name in fns:
            out.append(os.path.join(dp, name))
    return out


def package(dll, out_dir, repo=REPO, say=print):
    """TubeKit's players' zip, H3VR2-TubeKit-<version>.zip -> its path"""
    import json
    import tempfile
    ver = version(repo)
    tmp = tempfile.mkdtemp(prefix="tubekit_kitpack_")
    try:
        folder = layout(dll, os.path.join(tmp, FOLDER), repo)
        os.makedirs(out_dir, exist_ok=True)
        path = os.path.join(out_dir, f"H3VR2-TubeKit-{ver}.zip")
        man = {"name": "TubeKit", "version_number": ver,
               "description": "A shared library for RETUBED mods. Mods that need it say so on the Mods page.",
               "website_url": "", "dependencies": []}
        with zipfile.ZipFile(path + ".part", "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
            def put(name, data):
                info = zipfile.ZipInfo(name, STAMP)
                info.compress_type = zipfile.ZIP_DEFLATED
                info.external_attr = 0o644 << 16
                z.writestr(info, data)
            put("manifest.json", (json.dumps(man, indent=2) + "\n").encode())
            for dp, dns, fns in os.walk(folder):
                dns.sort()
                for f in sorted(fns):
                    p = os.path.join(dp, f)
                    with open(p, "rb") as fh:
                        put(os.path.relpath(p, folder).replace(os.sep, "/"), fh.read())
        os.replace(path + ".part", path)
        say(f"{path}")
        return path
    finally:
        rmtree(tmp)
