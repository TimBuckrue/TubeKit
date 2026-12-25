"""tubekit.py unity-new: a Unity project for making RETUBED mods with TubeKit for Unity.

    <folder>\\
      Packages\\manifest.json                  URP 17.3.0, the Unity modules an item project needs, and TubeKit for
                                              Unity as a file: reference to the package
      Packages\\com.retubed.tubekit\\          with --embed: a copy of the package instead (Unity's embedded package)
      ProjectSettings\\TubeKitProject.json     with --name: the first profile's name, for Set Up Project
      ProjectSettings\\ProjectVersion.txt      Unity 6000.3.3f1
      ProjectSettings\\ProjectSettings.asset   Direct3D 11 as the graphics API of Windows, the editor's platform: Unity
                                              6000.3 on Direct3D 12 can make the editor's menus flash and its panes
                                              show each other's pictures. Unity fills in the rest on first open
      Assets\\
      .gitignore                              Unity's own folders, and TubeKitBuild (the profiles' build folders)

The package is found beside these tools (..\\unity\\com.retubed.tubekit from tools), in TubeKit's repository and in
TubeKit as installed in RETUBED alike, or given with --package. Unity writes everything else on first open. TubeKit >
Set Up Project then makes the URP asset, sets linear color, and makes a first profile.

tubekit.py unity-use: a project of another setup (a copy of the package under Assets or Packages, or a reference to an
old install) moved onto the package beside these tools, the setup unity-new makes. TubeKit's line in
Packages\\manifest.json is written first, with the same file: reference, then the old copy goes to the Recycle Bin.
The TubeKit window's Use RETUBED's Copy runs it.

tubekit.py unity-update: Update Unity Project.cmd's work. It finds the project's own copies of the package (under
Assets at any depth, and embedded under Packages) and a manifest line that names another place, says what it found,
asks once, and moves the project with unity-use. It refuses a folder that is not a Unity project, a project Unity has
open, and a copy whose scripts have other IDs than the package's.
"""
import json
import os
import re
import shutil
import sys

from .common import ToolError, version_tuple, write_text

TOOLS = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PACKAGE = "com.retubed.tubekit"
UNITY = "6000.3.3f1"
UNITY_REVISION = "ef04196de0d6"
URP = "17.3.0"
# the last line: on first open TubeKit for Unity offers Set Up Project in a box of its own (ProjectSetup.Offer), and the
# menu item does the same when the box was closed with Not Now
FIRST_OPEN = "When it first opens, a TubeKit box offers Set Up Project. Press Set Up Project."
# particlesystem: a level's Particle Systems (the level feature "particles") need Unity's module, as the development project has it
MODULES = ("animation", "assetbundle", "audio", "imageconversion", "imgui", "jsonserialize", "particlesystem", "physics", "ui",
           "uielements")
# the player settings Unity reads on first open: only the graphics API of Windows, the editor's platform, as Direct3D 11
# (02000000) and not chosen by Unity. TubeKit's own development project (unity\\DevProject) has the same lines
PROJECT_SETTINGS = """%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!129 &1
PlayerSettings:
  m_ObjectHideFlags: 0
  serializedVersion: 28
  m_BuildTargetGraphicsAPIs:
  - m_BuildTarget: WindowsStandaloneSupport
    m_APIs: 02000000
    m_Automatic: 0
"""
GITIGNORE = """# Unity's own folders: it makes them again
/[Ll]ibrary/
/[Tt]emp/
/[Oo]bj/
/[Bb]uild/
/[Bb]uilds/
/[Ll]ogs/
/[Uu]ser[Ss]ettings/
/[Mm]emoryCaptures/
/[Rr]ecordings/

# TubeKit for Unity: each profile's TubeKit project, its builds, zips, and test results
/TubeKitBuild/

# editors
.vs/
.vscode/
.idea/
*.csproj
*.sln
*.suo
*.user
*.userprefs
*.pidb
*.booproj
*.tmp
*.pdb
*.mdb
*.opendb
*.VC.db
sysinfo.txt
crashlytics-build.properties
"""


def default_package():
    """TubeKit for Unity beside these tools: <TubeKit>\\unity\\com.retubed.tubekit"""
    return os.path.join(os.path.dirname(TOOLS), "unity", PACKAGE)


def is_package(folder):
    try:
        with open(os.path.join(folder, "package.json"), encoding="utf-8-sig") as f:
            return json.load(f).get("name") == PACKAGE
    except (OSError, ValueError, AttributeError):
        return False


def file_reference(package, packages_dir):
    """the manifest's file: reference, relative to the Packages folder when both are on one drive"""
    try:
        rel = os.path.relpath(package, packages_dir)
    except ValueError:
        rel = package
    return "file:" + rel.replace("\\", "/")


def manifest(package_ref):
    deps = {PACKAGE: package_ref} if package_ref else {}
    deps["com.unity.render-pipelines.universal"] = URP
    for m in MODULES:
        deps[f"com.unity.modules.{m}"] = "1.0.0"
    return json.dumps({"dependencies": deps}, indent=2) + "\n"


def make(folder, name=None, package=None, embed=False, say=print):
    """the project at folder -> its path. Raises ToolError for a folder that is not empty or a missing package"""
    dest = os.path.abspath(folder)
    if os.path.isfile(dest) or (os.path.isdir(dest) and os.listdir(dest)):
        raise ToolError(f"{dest} is not empty. Give a new folder.", 2)
    pkg = os.path.abspath(package) if package else default_package()
    if not is_package(pkg):
        raise ToolError(f"TubeKit for Unity is not at {pkg}. Give its folder with --package.", 2)
    packages = os.path.join(dest, "Packages")
    os.makedirs(packages, exist_ok=True)
    os.makedirs(os.path.join(dest, "Assets"), exist_ok=True)
    if embed:
        # a package folder inside Packages is Unity's embedded package: the manifest does not name it
        shutil.copytree(pkg, os.path.join(packages, PACKAGE), ignore=shutil.ignore_patterns("__pycache__", "*.pyc"))
        ref = None
    else:
        ref = file_reference(pkg, packages)
    write_text(os.path.join(packages, "manifest.json"), manifest(ref))
    write_text(os.path.join(dest, "ProjectSettings", "ProjectVersion.txt"),
               f"m_EditorVersion: {UNITY}\nm_EditorVersionWithRevision: {UNITY} ({UNITY_REVISION})\n")
    write_text(os.path.join(dest, "ProjectSettings", "ProjectSettings.asset"), PROJECT_SETTINGS)
    write_text(os.path.join(dest, ".gitignore"), GITIGNORE)
    if name:
        # read by TubeKit > Set Up Project as the first profile's name
        write_text(os.path.join(dest, "ProjectSettings", "TubeKitProject.json"), json.dumps({"name": name}, indent=2) + "\n")
    say(f"New Unity project in {dest}.")
    say(f"Open it with Unity {UNITY}.")
    say(FIRST_OPEN)
    return dest


# TubeKit's entry in a manifest's dependencies: its name, then its value as a JSON string
_ENTRY = re.compile(r'"' + re.escape(PACKAGE) + r'"\s*:\s*"(?:[^"\\]|\\.)*"')
_DEPENDENCIES = re.compile(r'"dependencies"\s*:\s*\{')


def set_reference(text, ref):
    """a manifest's text with TubeKit's entry set to ref, every other byte as it was. Raises ToolError for a manifest
    that is not JSON or has no dependencies"""
    try:
        before = json.loads(text)
    except ValueError as e:
        raise ToolError(f"Packages\\manifest.json is not valid JSON: {e}", 2)
    if not isinstance(before, dict) or not isinstance(before.get("dependencies"), dict):
        raise ToolError("Packages\\manifest.json has no dependencies.", 2)
    value = json.dumps(ref)
    entry = f'"{PACKAGE}": {value}'
    if _ENTRY.search(text):
        out = _ENTRY.sub(lambda m: entry, text, count=1)
    else:
        m = _DEPENDENCIES.search(text)
        if m is None:
            raise ToolError("Packages\\manifest.json has no dependencies.", 2)
        nl = "\r\n" if "\r\n" in text else "\n"
        rest = text[m.end():]
        ws = rest[:len(rest) - len(rest.lstrip())]
        if rest.lstrip().startswith("}"):
            # an empty list: the entry on a line of its own, the brace back at the line's own indent
            line = text[text.rfind("\n", 0, m.start()) + 1:m.start()]
            indent = line[:len(line) - len(line.lstrip())]
            out = text[:m.end()] + nl + indent + "  " + entry + nl + indent + rest.lstrip()
        else:
            # the next entry's own line start and indent, so the new line looks like the others
            inner = ws.split("\n")[-1] if "\n" in ws else " "
            out = text[:m.end()] + (nl if "\n" in ws else "") + inner + entry + "," + ws + rest.lstrip()
    after = json.loads(out)
    deps = after.get("dependencies", {})
    if deps.get(PACKAGE) != ref or {k: v for k, v in deps.items() if k != PACKAGE} != \
            {k: v for k, v in before["dependencies"].items() if k != PACKAGE}:
        raise ToolError("Packages\\manifest.json could not be changed safely. Change TubeKit's line by hand: "
                        f'"{PACKAGE}": {value}', 1)
    return out


def recycle(paths):
    """paths to the Recycle Bin, never deleted for good: Windows asks first when one cannot be recycled. Raises
    ToolError when any is still there"""
    paths = [os.path.abspath(p) for p in paths if os.path.exists(p)]
    if not paths:
        return
    if sys.platform != "win32":
        raise ToolError("The Recycle Bin is Windows' own. Move the old copy out of the project by hand.", 1)
    import ctypes
    from ctypes import wintypes

    class SHFILEOPSTRUCTW(ctypes.Structure):
        _fields_ = [("hwnd", wintypes.HWND), ("wFunc", wintypes.UINT), ("pFrom", wintypes.LPCWSTR),
                    ("pTo", wintypes.LPCWSTR), ("fFlags", ctypes.c_ushort), ("fAnyOperationsAborted", wintypes.BOOL),
                    ("hNameMappings", ctypes.c_void_p), ("lpszProgressTitle", wintypes.LPCWSTR)]

    fo_delete = 3
    # silent, no question, no error box, to the Recycle Bin, and a warning before anything would be deleted for good
    flags = 0x0004 | 0x0010 | 0x0400 | 0x0040 | 0x4000
    op = SHFILEOPSTRUCTW(None, fo_delete, "\0".join(paths) + "\0", None, flags, False, None, None)
    code = ctypes.windll.shell32.SHFileOperationW(ctypes.byref(op))
    left = [p for p in paths if os.path.exists(p)]
    if code != 0 or op.fAnyOperationsAborted or left:
        raise ToolError(f"{(left or paths)[0]} could not go to the Recycle Bin. Close the programs that use it and try again.", 1)


def _inside(path, folder):
    try:
        return os.path.commonpath([os.path.normcase(path), os.path.normcase(folder)]) == os.path.normcase(folder)
    except ValueError:
        return False


def use(project, package=None, old=None, say=print, recycler=None):
    """the Unity project at project moved onto the package (default: the one beside these tools): TubeKit's line in
    Packages\\manifest.json first, then each old copy at old (a folder or a list of them), if given, to the Recycle Bin
    with its .meta. Raises ToolError, with the manifest as it was, when anything is refused or fails"""
    dest = os.path.abspath(project)
    packages = os.path.join(dest, "Packages")
    manifest_path = os.path.join(packages, "manifest.json")
    if not os.path.isfile(manifest_path):
        raise ToolError(f"{dest} is not a Unity project: Packages\\manifest.json is missing.", 2)
    pkg = os.path.abspath(package) if package else default_package()
    if not is_package(pkg):
        raise ToolError(f"TubeKit for Unity is not at {pkg}. Give its folder with --package.", 2)
    olds = [old] if isinstance(old, str) else list(old or [])
    gone, firsts = [], []
    for each in olds:
        o = os.path.abspath(each)
        if not is_package(o):
            raise ToolError(f"{o} is not TubeKit for Unity: its package.json does not name {PACKAGE}. Nothing was changed.", 2)
        if os.path.normcase(o) == os.path.normcase(pkg):
            raise ToolError(f"{o} is the copy the project is moved onto. Nothing was changed.", 2)
        if not _inside(o, dest) or os.path.normcase(o) == os.path.normcase(dest):
            raise ToolError(f"{o} is outside the project. TubeKit only removes a copy inside it. Nothing was changed.", 2)
        if not (_inside(o, os.path.join(dest, "Assets")) or _inside(o, packages)):
            raise ToolError(f"{o} is not under Assets or Packages. TubeKit leaves it alone. Nothing was changed.", 2)
        firsts.append(o)
        gone += [o] + ([o + ".meta"] if os.path.isfile(o + ".meta") else [])
    with open(manifest_path, "rb") as f:
        raw = f.read()
    text = raw.decode("utf-8-sig")
    bom = raw.startswith(b"\xef\xbb\xbf")
    new = set_reference(text, file_reference(pkg, packages))
    changed = new != text
    if changed:
        tmp = manifest_path + ".tmp"
        with open(tmp, "wb") as f:
            f.write((b"\xef\xbb\xbf" if bom else b"") + new.encode("utf-8"))
        os.replace(tmp, manifest_path)
    try:
        (recycler or recycle)(gone)
    except Exception:
        if changed:
            with open(manifest_path, "wb") as f:
                f.write(raw)
        raise
    say(f"The project uses TubeKit for Unity at {pkg}.")
    for o in firsts:
        say(f"{o} is in the Recycle Bin.")
    return dest


# ---------------------------------------------------------------------------------------------- unity-update
# "Update Unity Project.cmd": a project whose TubeKit for Unity was copied in by hand, or whose manifest names an old
# install, found and moved onto the package beside these tools after one question. unity-use does the moving.

VERSION_FILE = os.path.join("ProjectSettings", "ProjectVersion.txt")
LOCK_FILE = os.path.join("Temp", "UnityLockfile")
_GUID = re.compile(r"^guid:\s*([0-9a-fA-F]{32})\s*$", re.M)


def package_version(folder):
    """the version a package.json says, or None"""
    try:
        with open(os.path.join(folder, "package.json"), encoding="utf-8-sig") as f:
            v = json.load(f).get("version")
        return v if isinstance(v, str) and v.strip() else None
    except (OSError, ValueError, AttributeError):
        return None


def find_copies(project, package=None):
    """every copy of TubeKit for Unity Unity imports in the project: a folder under Assets, at any depth, or straight
    under Packages (an embedded package) whose package.json names com.retubed.tubekit. Never the package itself, and
    never a folder Unity skips (a name that starts with a dot or ends with ~)"""
    dest = os.path.abspath(project)
    pkg = os.path.normcase(os.path.abspath(package or default_package()))
    found = []
    assets = os.path.join(dest, "Assets")
    for dp, dns, _ in os.walk(assets):
        dns[:] = sorted(d for d in dns if not d.startswith(".") and not d.endswith("~"))
        if dp != assets and is_package(dp):
            if os.path.normcase(dp) != pkg:
                found.append(dp)
            dns[:] = []
    packages = os.path.join(dest, "Packages")
    if os.path.isdir(packages):
        for d in sorted(os.listdir(packages)):
            f = os.path.join(packages, d)
            if os.path.isdir(f) and not d.startswith(".") and not d.endswith("~") and is_package(f) and os.path.normcase(f) != pkg:
                found.append(f)
    return found


def manifest_entry(project):
    """TubeKit's value in the project's Packages\\manifest.json, or None. Raises ToolError for a manifest that is not JSON"""
    path = os.path.join(os.path.abspath(project), "Packages", "manifest.json")
    try:
        with open(path, encoding="utf-8-sig") as f:
            doc = json.load(f)
    except ValueError as e:
        raise ToolError(f"Packages\\manifest.json is not valid JSON: {e}", 2)
    deps = doc.get("dependencies") if isinstance(doc, dict) else None
    v = deps.get(PACKAGE) if isinstance(deps, dict) else None
    return v if isinstance(v, str) else None


def entry_target(project, value):
    """the folder a manifest's file: value names, or None for anything else (a version, a git URL, a tarball)"""
    if not value or not value.startswith("file:") or value.lower().endswith((".tgz", ".tar.gz")):
        return None
    path = value[len("file:"):]
    if path.startswith("///"):
        path = path[3:]
    elif path.startswith("//"):
        path = path[2:]
    return os.path.normpath(os.path.join(os.path.abspath(project), "Packages", path))


def unity_open(project):
    """True when Unity has the project open: it keeps Temp\\UnityLockfile open, and Windows then refuses to open the
    file for writing. A lock file left behind by a Unity that ended opens, and counts as closed"""
    lock = os.path.join(os.path.abspath(project), LOCK_FILE)
    if not os.path.isfile(lock):
        return False
    try:
        with open(lock, "r+b"):
            return False
    except PermissionError:
        return True
    except OSError:
        return True


def editor_version(project):
    """the Unity version ProjectSettings\\ProjectVersion.txt names, or None"""
    try:
        with open(os.path.join(os.path.abspath(project), VERSION_FILE), encoding="utf-8-sig") as f:
            for line in f:
                if line.startswith("m_EditorVersion:"):
                    return line.split(":", 1)[1].strip() or None
    except OSError:
        pass
    return None


def script_ids(folder):
    """each script's GUID in a copy, by its path from the copy's folder"""
    out = {}
    for sub in ("Editor", "Runtime"):
        root = os.path.join(folder, sub)
        for dp, _, fns in os.walk(root):
            for fn in fns:
                if fn.endswith(".cs.meta"):
                    p = os.path.join(dp, fn)
                    try:
                        with open(p, encoding="utf-8") as f:
                            m = _GUID.search(f.read())
                    except OSError:
                        continue
                    if m:
                        out[os.path.relpath(p, folder).lower()] = m.group(1).lower()
    return out


def other_ids(copy, package):
    """True when a script both have carries another GUID in the copy: Unity gave the copy new IDs (it met a second copy),
    and the project's items may name them"""
    a, b = script_ids(copy), script_ids(package)
    return any(a[k] != b[k] for k in a.keys() & b.keys())


def _yes(answer):
    return (answer or "").strip().lower() in ("y", "yes")


def update(project, package=None, yes=False, ask=input, say=print, recycler=None):
    """Update Unity Project.cmd's work: the project's own copies and an old manifest line found, said, asked about once,
    then moved onto the package beside these tools by use(). Returns 0 when done, nothing was needed, or the person said
    no. Raises ToolError for what is refused"""
    dest = os.path.abspath((project or "").strip().strip('"'))
    if not (os.path.isdir(os.path.join(dest, "Assets")) and os.path.isfile(os.path.join(dest, "Packages", "manifest.json"))
            and os.path.isdir(os.path.join(dest, "ProjectSettings"))):
        raise ToolError(f"{dest} is not a Unity project. A Unity project's folder holds Assets, Packages\\manifest.json, "
                        "and ProjectSettings. Give the folder you open in Unity Hub.", 2)
    pkg = os.path.abspath(package) if package else default_package()
    if not is_package(pkg):
        raise ToolError(f"TubeKit for Unity is not at {pkg}. Install TubeKit again on RETUBED's Mods page.", 2)
    if unity_open(dest):
        raise ToolError("Unity has this project open. Close Unity, then run this again.", 2)
    ours = package_version(pkg) or "of unknown version"
    say(f"Unity project: {dest}")
    say(f"TubeKit for Unity in RETUBED: {ours}")
    unity = editor_version(dest)
    if unity and unity != UNITY:
        say(f"This project is for Unity {unity}. TubeKit is made for Unity {UNITY}.")
    copies = find_copies(dest, pkg)
    value = manifest_entry(dest)
    want = file_reference(pkg, os.path.join(dest, "Packages"))
    target = entry_target(dest, value)
    line_ok = value is not None and (value == want or (target is not None and os.path.normcase(target) == os.path.normcase(pkg)))
    if not copies and line_ok:
        say("This project already uses TubeKit for Unity from RETUBED. Nothing was changed.")
        return 0
    for c in copies:
        say(f"A copy of TubeKit for Unity {package_version(c) or 'of unknown version'} is in {c}.")
    if value is None:
        if not copies:
            say("The project does not name TubeKit for Unity in Packages\\manifest.json.")
    elif not line_ok:
        if target is not None:
            where = target if os.path.isdir(target) else target + ", which is not there"
            say(f"Packages\\manifest.json names TubeKit for Unity at {where}.")
        else:
            say(f"Packages\\manifest.json names TubeKit for Unity as {value}.")
    for c in copies:
        if other_ids(c, pkg):
            raise ToolError(f"The scripts in {c} have other IDs than RETUBED's copy, and your items may use them, so TubeKit "
                            "leaves this project as it is. Make a new project with New Unity Project.cmd and move your "
                            "items into it.", 2)
    newer = [c for c in copies if version_tuple(package_version(c)) and version_tuple(ours) and
             version_tuple(package_version(c)) > version_tuple(ours)]
    for c in newer:
        say(f"The copy in {c} is newer than RETUBED's. Updating moves the project back to {ours}. Update TubeKit on "
            f"RETUBED's Mods page first to keep {package_version(c)}.")
    say("")
    say(f"After the update the project uses TubeKit for Unity {ours} from RETUBED and follows its updates."
        + (" The copies go to the Recycle Bin, never deleted for good." if len(copies) > 1 else
           " The copy goes to the Recycle Bin, never deleted for good." if copies else ""))
    answer = ""
    if not yes:
        try:
            answer = ask("Update the project? Type Y and press Enter: ")
        except EOFError:
            answer = ""
    if not yes and not _yes(answer):
        say("Nothing was changed.")
        return 0
    try:
        use(dest, package=pkg, old=copies, say=lambda s: None, recycler=recycler)
    except ToolError as e:
        if "Recycle Bin" not in str(e):
            raise
        raise ToolError(f"{e} Packages\\manifest.json is as it was.", e.code)
    say("")
    say("Packages\\manifest.json now names TubeKit for Unity in RETUBED.")
    for c in copies:
        say(f"{c} is in the Recycle Bin.")
    say("Open the project in Unity. It imports TubeKit for Unity again, which takes a minute or two.")
    return 0
