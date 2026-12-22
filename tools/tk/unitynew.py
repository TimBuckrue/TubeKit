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
"""
import json
import os
import shutil

from .common import ToolError, write_text

TOOLS = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PACKAGE = "com.retubed.tubekit"
UNITY = "6000.3.3f1"
UNITY_REVISION = "ef04196de0d6"
URP = "17.3.0"
# the last line: on first open TubeKit for Unity offers Set Up Project in a box of its own (ProjectSetup.Offer), and the
# menu item does the same when the box was closed with Not Now
FIRST_OPEN = "When it first opens, a TubeKit box offers Set Up Project. Press Set Up Project."
MODULES = ("animation", "assetbundle", "audio", "imageconversion", "imgui", "jsonserialize", "physics", "ui",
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
