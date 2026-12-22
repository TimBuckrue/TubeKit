"""Where the tools' tests find what they need, from environment variables (nothing local is written into the
repository):

    TUBEKIT_RETUBED   a RETUBED folder set up once with mods on: its compiler, .NET, game, and BepInEx build the mods
    TUBEKIT_DLL       the TubeKit.dll to build against (default: TubeKit's build\\TubeKit.dll)
    TUBEKIT_RECOMP    RETUBED's source (the folder with release\\modman.py), for a RETUBED folder older than 0.2.14,
                      whose Mods page code the packager installs the zip with. Default: ..\\..\\recomp beside TubeKit
A test whose part is missing is skipped, and says what to set.
"""
import os
import shutil
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools"))

from tk.retubed import Retubed  # noqa: E402


def retubed():
    d = os.environ.get("TUBEKIT_RETUBED")
    if d and os.path.isfile(os.path.join(d, "app", "dotnet", "dotnet.exe")):
        r = Retubed(d)
        if r.managed():
            return r
    return None


def tubekit_dll():
    for c in (os.environ.get("TUBEKIT_DLL"), os.path.join(ROOT, "build", "TubeKit.dll")):
        if c and os.path.isfile(c):
            return os.path.abspath(c)
    return None


def use_recomp():
    """points TUBEKIT_RECOMP at RETUBED's source when it is not set and the source is beside TubeKit"""
    if not os.environ.get("TUBEKIT_RECOMP"):
        d = os.path.normpath(os.path.join(ROOT, "..", "..", "recomp"))
        if os.path.isfile(os.path.join(d, "release", "modman.py")):
            os.environ["TUBEKIT_RECOMP"] = d
    return os.environ.get("TUBEKIT_RECOMP")


READY = bool(retubed() and tubekit_dll())
WHY = "set TUBEKIT_RETUBED to a RETUBED folder set up once with mods on, and build TubeKit (or set TUBEKIT_DLL)"


def temp(prefix):
    d = tempfile.mkdtemp(prefix=prefix)
    return d, lambda: shutil.rmtree(d, True)
