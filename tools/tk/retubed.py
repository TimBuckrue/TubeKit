"""A RETUBED folder and what the tools need of it: the game, BepInEx, the compiler, .NET, Python, and RETUBED's own
mod manager code. C:\\RETUBED is the example.

    C:\\RETUBED\\RETUBED.exe
    C:\\RETUBED\\app\\release.json                       {"version": ..., "game_build": ...}
    C:\\RETUBED\\app\\python\\python.exe                  the Python these tools run on
    C:\\RETUBED\\app\\tools\\roslyn\\...\\csc.dll           the C# compiler
    C:\\RETUBED\\app\\dotnet\\dotnet.exe                  the .NET that runs it
    C:\\RETUBED\\app\\converter\\recomp\\release\\modman.py the Mods page's code (RETUBED 0.2.14 and later)
    C:\\RETUBED\\app\\converter\\recomp\\player\\pe_meta.py the DLL metadata reader
    C:\\RETUBED\\recompdata\\game\\                       the game, its recomp_player.json, launch.py
    C:\\RETUBED\\recompdata\\mods\\BepInEx\\              BepInEx (mods on), plugins, config
    C:\\RETUBED\\recompdata\\mods\\doorstop\\winhttp.dll  the loader RETUBED puts beside the game program

For TubeKit's own tests, TUBEKIT_RECOMP names a RETUBED source tree (the folder with release\\modman.py) for a RETUBED
folder too old to have the Mods page's code.
"""
import glob
import importlib.util
import json
import os
import sys

from .common import ToolError, version_tuple

DEFAULT = r"C:\RETUBED"
_loaded = {}


class Retubed:
    def __init__(self, folder):
        self.root = os.path.abspath(folder)

    # ---- layout
    @property
    def app(self):
        return os.path.join(self.root, "app")

    @property
    def data(self):
        return os.path.join(self.root, "recompdata")

    @property
    def game(self):
        return os.path.join(self.data, "game")

    @property
    def mods(self):
        return os.path.join(self.data, "mods")

    @property
    def bepinex(self):
        return os.path.join(self.mods, "BepInEx")

    @property
    def plugins(self):
        return os.path.join(self.bepinex, "plugins")

    @property
    def roslyn(self):
        return os.path.join(self.app, "tools", "roslyn")

    @property
    def dotnet(self):
        return os.path.join(self.app, "dotnet", "dotnet.exe")

    @property
    def python(self):
        return os.path.join(self.app, "python", "python.exe")

    @property
    def kept_winhttp(self):
        return os.path.join(self.mods, "doorstop", "winhttp.dll")

    def release(self):
        """app\\release.json, or {}"""
        try:
            with open(os.path.join(self.app, "release.json"), encoding="utf-8-sig") as f:
                return json.load(f)
        except (OSError, ValueError):
            return {}

    @property
    def version(self):
        return self.release().get("version")

    def player_json(self):
        p = os.path.join(self.game, "recomp_player.json")
        try:
            with open(p, encoding="utf-8-sig") as f:
                return json.load(f)
        except (OSError, ValueError):
            return None

    @property
    def game_exe(self):
        cfg = self.player_json() or {}
        return os.path.join(self.game, cfg.get("exe") or "RETUBED.exe")

    def managed(self):
        found = sorted(glob.glob(os.path.join(self.game, "*_Data", "Managed")))
        return found[0] if found and os.path.isfile(os.path.join(found[0], "mscorlib.dll")) else None

    # ---- checks
    def check_build_tools(self):
        """raises ToolError when this folder cannot build a mod"""
        if not os.path.isdir(self.app):
            raise ToolError(f"{self.root} is not a RETUBED folder (no app folder in it). Give your RETUBED folder, "
                            "such as C:\\RETUBED, with --retubed or in tubekit.json.", 2)
        if not self.managed():
            raise ToolError(f"The game is not set up in {self.root} yet. Start RETUBED and press Set Up first.", 2)
        if not os.path.isfile(os.path.join(self.bepinex, "core", "BepInEx.dll")):
            raise ToolError(f"BepInEx is not in {self.root} yet. Turn mods on in RETUBED's Mods page, then try again.", 2)
        if not os.path.isfile(self.dotnet) or not os.path.isdir(self.roslyn):
            raise ToolError(f"{self.root} has no compiler (app\\tools\\roslyn and app\\dotnet). Update RETUBED.", 2)

    def game_running(self):
        """[(pid, path)] of this folder's game program while it runs"""
        from . import winproc
        return winproc.running([self.game_exe])

    def refuse_while_running(self, doing):
        run = self.game_running()
        if run:
            raise ToolError(f"The game from {self.root} is running (process {run[0][0]}). Close it, then {doing} again.", 2)

    # ---- RETUBED's own code
    def source_dir(self, sub):
        """app\\converter\\recomp\\<sub>, else TUBEKIT_RECOMP\\<sub> (a RETUBED source tree), else None"""
        for base in (os.path.join(self.app, "converter", "recomp"), os.environ.get("TUBEKIT_RECOMP")):
            if base and os.path.isdir(os.path.join(base, sub)):
                return os.path.join(base, sub)
        return None

    def modman(self):
        """RETUBED's mod manager module (modman.py), or None when this RETUBED has none"""
        d = self.source_dir("release")
        if not d or not os.path.isfile(os.path.join(d, "modman.py")):
            d = os.environ.get("TUBEKIT_RECOMP")
            d = os.path.join(d, "release") if d else None
            if not d or not os.path.isfile(os.path.join(d, "modman.py")):
                return None
        key = ("modman", os.path.normcase(d))
        if key not in _loaded:
            if d not in sys.path:
                sys.path.insert(0, d)
            import modman  # noqa: E402  (RETUBED's own, from its folder)
            if os.path.normcase(os.path.dirname(os.path.abspath(modman.__file__))) != os.path.normcase(d):
                sys.modules.pop("modman", None)
                modman = _load_path("modman", os.path.join(d, "modman.py"))
            _loaded[key] = modman
        return _loaded[key]

    def modupdate(self):
        """RETUBED's mod update rules (modupdate.py, beside modman.py), or None when this RETUBED has none"""
        mm = self.modman()
        if mm is None:
            return None
        d = os.path.dirname(os.path.abspath(mm.__file__))
        if not os.path.isfile(os.path.join(d, "modupdate.py")):
            return None
        key = ("modupdate", os.path.normcase(d))
        if key not in _loaded:
            import modupdate  # noqa: E402  (RETUBED's own, beside its modman)
            if os.path.normcase(os.path.dirname(os.path.abspath(modupdate.__file__))) != os.path.normcase(d):
                sys.modules.pop("modupdate", None)
                modupdate = _load_path("modupdate", os.path.join(d, "modupdate.py"))
            _loaded[key] = modupdate
        return _loaded[key]

    def pe_meta(self):
        """RETUBED's metadata reader module (pe_meta.py), or None"""
        d = self.source_dir("player")
        p = os.path.join(d, "pe_meta.py") if d else None
        if not p or not os.path.isfile(p):
            return None
        key = ("pe_meta", os.path.normcase(p))
        if key not in _loaded:
            _loaded[key] = _load_path("_tubekit_pe_meta", p)
        return _loaded[key]

    def setup_busy(self):
        """RETUBED is building or updating this folder now"""
        d = self.source_dir("release")
        if not d or not os.path.isfile(os.path.join(d, "rl_build.py")):
            return False
        try:
            if d not in sys.path:
                sys.path.insert(0, d)
            import rl_build
            return bool(rl_build.setup_busy(self.data, wait=1.0))
        except Exception:  # noqa: BLE001  (an older RETUBED: no lock to look at)
            return False

    def mods_on(self):
        try:
            with open(os.path.join(self.mods, "mods.json"), encoding="utf-8") as f:
                return bool(json.load(f).get("on"))
        except (OSError, ValueError):
            return False

    def installed_tubekit(self):
        """the TubeKit.dll in this RETUBED's plugins (the newest file when there are several), or None"""
        hits = glob.glob(os.path.join(self.plugins, "**", "TubeKit.dll"), recursive=True)
        return max(hits, key=os.path.getmtime) if hits else None


def _load_path(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def find(arg=None, project=None):
    """the RETUBED folder: --retubed, else tubekit.json's "retubed", else TUBEKIT_RETUBED, else the one this Python
    belongs to (<RETUBED>\\app\\python), else C:\\RETUBED"""
    here = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(sys.executable))))
    for c in (arg, (project or {}).get("retubed") if isinstance(project, dict) else getattr(project, "retubed", None),
              os.environ.get("TUBEKIT_RETUBED"),
              here if os.path.isfile(os.path.join(here, "app", "release.json")) else None, DEFAULT):
        if c:
            return Retubed(c)
    return Retubed(DEFAULT)


def tubekit_dll(retubed, explicit=None):
    """the TubeKit.dll a mod is built against: --tubekit, else TUBEKIT_DLL, else the one beside these tools (TubeKit's
    own plugin folder), else the one installed in RETUBED, else TubeKit's own build folder (the TubeKit repository)"""
    tools = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    for c in (explicit, os.environ.get("TUBEKIT_DLL"), os.path.join(os.path.dirname(tools), "TubeKit.dll"),
              retubed.installed_tubekit() if retubed else None,
              os.path.join(os.path.dirname(tools), "build", "TubeKit.dll")):
        if c and os.path.isfile(c):
            stale_repo_build(os.path.abspath(c))
            return os.path.abspath(c)
    raise ToolError("TubeKit.dll was not found. Install TubeKit on RETUBED's Mods page, or give --tubekit <TubeKit.dll>.", 2)


def stale_repo_build(dll):
    """refuses a TubeKit.dll of TubeKit's repository's build folder that is older than a source: a mod built or tested
    against it would miss what was added since"""
    repo = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    build = os.path.join(repo, "build")
    src = os.path.join(repo, "src")
    if not os.path.isdir(src) or not os.path.normcase(dll).startswith(os.path.normcase(build) + os.sep):
        return
    newest, newest_t = None, 0.0
    for dp, dns, fns in os.walk(src):
        for f in fns:
            if f.endswith(".cs"):
                t = os.path.getmtime(os.path.join(dp, f))
                if t > newest_t:
                    newest, newest_t = os.path.join(dp, f), t
    if newest and os.path.getmtime(dll) < newest_t:
        raise ToolError(f"{dll} is older than {os.path.relpath(newest, repo)}. Build TubeKit again first:\n"
                        f"  python tools\\build.py --retubed <RETUBED>{'  --release' if os.sep + 'release' + os.sep in dll else ''}", 2)


def newer_or_same(a, b):
    ta, tb = version_tuple(a), version_tuple(b)
    return ta is not None and tb is not None and ta >= tb
