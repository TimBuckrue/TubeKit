"""The test runner: starts the game on the desktop with a private set of mods, waits for the self-test's results
file, and says pass or fail.

What a run does, in this order:
  1. refuses while a game from that RETUBED folder runs, or while RETUBED builds or updates it;
  2. stages a private BepInEx folder in <out>\\_stage\\BepInEx: BepInEx's core from the RETUBED folder, TubeKit, the
     mods under test, and a config folder of its own. The person's own plugins, config, and log are never read or
     changed, and they never change a test;
  3. puts RETUBED's winhttp.dll beside the game program when it is not there (as Play does with mods on) and takes it
     away again afterwards;
  4. starts the game through the game folder's own launch.py (as Play does) with --desktop: no headset, no console
     window, sound off unless asked for, straight into the Hub, a save folder of its own (<out>\\userdata, made fresh,
     or a copy of --saves), and the self-test switches;
  5. waits for the results file to say the run ended, for the game to end, or for the time limit;
  6. ends only the game it started (a Windows job object holds it and everything it starts);
  7. copies the logs to <out>, prints the failed checks and the summary, and writes <out>\\run.json.
The exit status is 0 only when the results file says every check passed.
"""
import glob
import json
import os
import shutil
import subprocess
import sys
import time
import zipfile

from . import results as R
from . import winproc
from .common import SUITE_RX, ToolError, rmtree, write_json, write_text
from .retubed import tubekit_dll

TOOLS_TK = os.path.dirname(os.path.abspath(__file__))
DEFAULT_TIMEOUT = 2400          # the default suite limit (1800 s) and 10 minutes for the start
GRACE = 20                      # seconds the game has to close by itself after its results are complete
BEPINEX_CFG = """## Written by TubeKit's test runner for this run only.
[Logging.Console]
Enabled = false

[Logging.Disk]
Enabled = true
LogLevels = All
"""


class Options:
    def __init__(self, **kw):
        self.retubed = None          # tk.retubed.Retubed
        self.mods = []               # the mod under test first: folders, zips, or DLLs
        self.tubekit = None          # TubeKit.dll or its folder; None: the one installed in RETUBED
        self.request = None          # "<GUID>:<suite>"
        self.timeout = DEFAULT_TIMEOUT
        self.out = None
        self.window = "aside"        # normal | aside | minimized
        self.sound = False
        self.opening = False
        self.keep = False
        self.saves = None
        self.config = []
        self.game_args = []
        self.fake_game = None        # tests: a Python script that stands in for the game
        self.quiet = False
        self.listing = False          # tubekit.py content: the content listing instead of a suite
        self.prefabs = True           # the listing reads the prefabs of rounds, magazines, and guns (templates, classes)
        self.sheets = None            # tubekit.py templates: the template IDs whose sheets are written instead of a suite
        self.hands = None             # tubekit.py hands: {"gloves": [IDs or "all"], "items": [IDs]} for the hand sheet
        self.items = None             # item sheets: {"ids": [IDs], "out": folder, "noTextures": bool}, alone or with sheets or hands
        self.installed = False        # with the player's own installed mods (copied, never changed)
        self.without_tubekit = False  # the game with the mods given and without TubeKit (a check of saves the game alone reads)
        self.__dict__.update(kw)


# ---- staging
def stage_mod(src, plugins):
    """one mod into the staged plugins folder -> its folder there"""
    src = os.path.abspath(src)
    if os.path.isdir(src):
        dest = os.path.join(plugins, os.path.basename(src.rstrip("\\/")))
        # a mod's own build folder: its files only, never the release build or the compiler's leftovers
        shutil.copytree(src, dest, ignore=shutil.ignore_patterns("obj", "release", "*.rsp", "__pycache__"))
        return dest
    low = src.lower()
    if low.endswith(".dll"):
        dest = os.path.join(plugins, os.path.splitext(os.path.basename(src))[0])
        os.makedirs(dest, exist_ok=True)
        shutil.copy2(src, dest)
        return dest
    if low.endswith(".zip"):
        return unzip_mod(src, plugins)
    raise ToolError(f"{src}: give a mod's folder, its DLL, or its zip.", 2)


def unzip_mod(path, plugins):
    """a mod's zip as the Mods page lays it out: plugins\\<Author>-<name> for a zip with manifest.json, files under
    BepInEx\\plugins or plugins where they say. Never writes outside the staged folder"""
    base = os.path.splitext(os.path.basename(path))[0]
    with zipfile.ZipFile(path) as z:
        names = [n for n in z.namelist() if not n.endswith("/")]
        manifest = None
        if "manifest.json" in names:
            try:
                manifest = json.loads(z.read("manifest.json").decode("utf-8-sig"))
            except ValueError:
                manifest = None
        parts = base.split("-")
        folder = base
        if manifest and len(parts) >= 3:
            folder = parts[0] + "-" + str(manifest.get("name") or parts[1])
        dest = os.path.join(plugins, folder)
        root = os.path.dirname(plugins)                       # the staged BepInEx folder
        for n in names:
            segs = [s for s in n.replace("\\", "/").split("/") if s]
            if any(s in ("..", ".") or ":" in s for s in segs) or not segs:
                raise ToolError(f"{path}: the entry {n} would leave its folder.", 2)
            low = [s.lower() for s in segs]
            if low[0] == "bepinex" and len(segs) > 2 and low[1] in ("plugins", "config", "patchers"):
                target = os.path.join(root, low[1], *segs[2:])
            elif low[0] in ("plugins", "config", "patchers") and len(segs) > 1:
                target = os.path.join(root, low[0], *segs[1:])
            else:
                target = os.path.join(dest, *segs)
            os.makedirs(os.path.dirname(target), exist_ok=True)
            with z.open(n) as fi, open(target, "wb") as fo:
                shutil.copyfileobj(fi, fo)
    return dest


def stage_tubekit(src, plugins):
    """TubeKit into the staged plugins: its installed folder whole, or a DLL with TubeKit's python folder beside it
    (the repository's build\\TubeKit.dll takes <repo>\\python)"""
    dest = os.path.join(plugins, "H3VR2-TubeKit")
    if os.path.isdir(src):
        shutil.copytree(src, dest, ignore=shutil.ignore_patterns("__pycache__"))
        return dest
    from . import kitpack
    os.makedirs(dest)
    shutil.copy2(src, os.path.join(dest, "TubeKit.dll"))
    beside = os.path.join(os.path.dirname(src), "python")
    if os.path.isdir(os.path.join(beside, "tubekit_py")):
        # an installed TubeKit's folder: its python folder as it is
        shutil.copytree(beside, os.path.join(dest, "python"), ignore=shutil.ignore_patterns("__pycache__", "tests"))
    elif kitpack.is_repo():
        # a build of TubeKit from its repository (build\\TubeKit.dll, or test-kit's own build): the repository's
        # python folder and its data files, as TubeKit's players' zip has them
        kitpack.add_python(dest)
    return dest


def same_tubekit(tk, found):
    """true when the TubeKit asked for (a DLL or an installed folder) is the one already staged: the same bytes"""
    import filecmp
    dll = os.path.join(tk, "TubeKit.dll") if tk and os.path.isdir(tk) else tk
    if not dll or not os.path.isfile(dll):
        return True
    return any(filecmp.cmp(dll, f, shallow=False) for f in found)


def stage(opts, stage_root):
    """the private BepInEx folder -> (its path, the preloader's path)"""
    r = opts.retubed
    core = os.path.join(r.bepinex, "core")
    if not os.path.isfile(os.path.join(core, "BepInEx.Preloader.dll")):
        raise ToolError(f"BepInEx is not in {r.root}. Turn mods on once in RETUBED's Mods page, then try again.", 2)
    bep = os.path.join(stage_root, "BepInEx")
    rmtree(stage_root)
    if os.path.isdir(stage_root):
        raise ToolError(f"{stage_root} cannot be cleared: a program still uses it.", 2)
    shutil.copytree(core, os.path.join(bep, "core"))
    plugins = os.path.join(bep, "plugins")
    for d in ("plugins", "config", "patchers"):
        os.makedirs(os.path.join(bep, d), exist_ok=True)
    # the same TubeKit the build uses, in the same order (tk.retubed.tubekit_dll); an installed TubeKit's folder whole
    tk = None
    if not opts.without_tubekit:
        tk = opts.tubekit if opts.tubekit and os.path.isdir(opts.tubekit) else tubekit_dll(r, opts.tubekit)
        if os.path.isfile(tk) and is_installed_folder(r, os.path.dirname(tk)):
            tk = os.path.dirname(tk)
    if opts.installed:
        # the player's own mods, copied (their folders are only read): TubeKit among them stays as installed
        for d in sorted(os.listdir(r.plugins)) if os.path.isdir(r.plugins) else []:
            src = os.path.join(r.plugins, d)
            if os.path.isdir(src):
                shutil.copytree(src, os.path.join(plugins, d), ignore=shutil.ignore_patterns("__pycache__"))
            elif d.lower().endswith(".dll"):
                shutil.copy2(src, plugins)
        cfg = os.path.join(r.bepinex, "config")
        if os.path.isdir(cfg):
            for f in os.listdir(cfg):
                if f.lower().endswith(".cfg") and f.lower() != "bepinex.cfg":
                    shutil.copy2(os.path.join(cfg, f), os.path.join(bep, "config"))
    if opts.without_tubekit:
        if opts.installed:
            raise ToolError("--without-tubekit cannot be used with the installed mods.", 2)
    else:
        found = glob.glob(os.path.join(plugins, "**", "TubeKit.dll"), recursive=True) if opts.installed else []
        if found and opts.tubekit and not same_tubekit(tk, found):
            # a TubeKit asked for by name wins over the installed one: the installed copy is taken out of the stage
            for f in found:
                d = os.path.dirname(f)
                if os.path.normcase(d) == os.path.normcase(plugins):
                    os.remove(f)
                else:
                    rmtree(d)
            found = []
        if not found:
            stage_tubekit(tk, plugins)
    for m in opts.mods:
        if not os.path.exists(m):
            raise ToolError(f"{m} was not found.", 2)
        stage_mod(m, plugins)
    same_guid(r, plugins)
    if opts.without_tubekit:
        found = [os.path.relpath(p, plugins) for p in glob.glob(os.path.join(plugins, "**", "TubeKit.dll"), recursive=True)]
        if found:
            raise ToolError("--without-tubekit: TubeKit would be loaded from " + ", ".join(found) + ". Give mods that do not carry it.", 2)
    write_text(os.path.join(bep, "config", "BepInEx.cfg"), BEPINEX_CFG)
    for c in opts.config:
        if os.path.isdir(c):
            for f in glob.glob(os.path.join(c, "*")):
                if os.path.isfile(f):
                    shutil.copy2(f, os.path.join(bep, "config"))
        elif os.path.isfile(c):
            shutil.copy2(c, os.path.join(bep, "config"))
        else:
            raise ToolError(f"--config {c} was not found.", 2)
    return bep, os.path.join(bep, "core", "BepInEx.Preloader.dll")


def is_installed_folder(r, folder):
    """a TubeKit folder as players have it: in RETUBED's plugins, or with its python and tools beside the DLL"""
    f = os.path.normcase(os.path.abspath(folder))
    return f.startswith(os.path.normcase(os.path.abspath(r.plugins)) + os.sep) or \
        (os.path.isdir(os.path.join(folder, "python", "tubekit_py")) and os.path.isdir(os.path.join(folder, "tools")))


def same_guid(r, plugins):
    """refuses when two staged DLLs are plugins with one GUID: BepInEx would load one of them, or neither"""
    if r.pe_meta() is None:
        return
    from . import dllmeta
    seen = {}
    for p in glob.glob(os.path.join(plugins, "**", "*.dll"), recursive=True):
        try:
            info = dllmeta.read(p, r)
        except ToolError:
            continue
        for pl in info["plugins"]:
            seen.setdefault(pl["guid"], []).append(os.path.relpath(p, plugins))
    twice = {g: ps for g, ps in seen.items() if len(ps) > 1}
    if twice:
        lines = [f"{g}: {', '.join(ps)}" for g, ps in sorted(twice.items())]
        raise ToolError("Two staged DLLs are the same plugin, so the test would not run the build you mean:\n  " +
                        "\n  ".join(lines) + "\nGive each mod once (a build folder holds only one build).", 2)


def game_args(opts, preloader, userdata):
    """what goes to the game after `--`"""
    a = ["--doorstop-enabled", "true", "--doorstop-target-assembly", os.path.abspath(preloader),
         "--enable-console", "false",
         "-recomp-userdata", os.path.abspath(userdata),
         ] + (["-tubekit-content-list", os.path.abspath(opts.out)] + ([] if opts.prefabs else ["-tubekit-content-no-prefabs"])
              + (["-tubekit-content-sounds"] if opts.sound else [])
              if opts.listing else
              ["-tubekit-template-sheets", os.path.abspath(opts.out), "-tubekit-template-ids", ",".join(opts.sheets)]
              if opts.sheets else
              hand_args(opts)
              if opts.hands is not None else
              []
              if opts.items is not None else
              ["-tubekit-selftest", opts.request, "-tubekit-selftest-out", os.path.abspath(opts.out)]) + item_args(opts) + [
         "-screen-fullscreen", "0", "-screen-width", "1280", "-screen-height", "720"]
    if opts.keep:
        a.append("-tubekit-selftest-keep")
    return a + list(opts.game_args)


def hand_args(opts):
    """the hand sheet's switches: the folder, then the gloves and the items when there are any"""
    a = ["-tubekit-hand-sheet", os.path.abspath(opts.out)]
    if opts.hands.get("gloves"):
        a += ["-tubekit-hand-gloves", ",".join(opts.hands["gloves"])]
    if opts.hands.get("items"):
        a += ["-tubekit-hand-items", ",".join(opts.hands["items"])]
    if opts.hands.get("noTextures"):
        a.append("-tubekit-hand-no-textures")
    return a


def item_args(opts):
    """the item sheet's switches, in any run that asks for item sheets: the folder, the IDs, and no pictures when asked"""
    if opts.items is None:
        return []
    a = ["-tubekit-item-sheet", os.path.abspath(opts.items["out"]), "-tubekit-item-ids", ",".join(opts.items["ids"])]
    if opts.items.get("noTextures"):
        a.append("-tubekit-item-no-textures")
    return a


def command(opts, args):
    """the program the runner starts: RETUBED's Python with gamestart.py, or a stand-in game for tests"""
    if opts.fake_game:
        return [sys.executable, "-E", "-s", opts.fake_game] + args
    py = opts.retubed.python
    if not os.path.isfile(py):
        py = sys.executable
    return [py, "-E", "-s", os.path.join(TOOLS_TK, "gamestart.py"), "--retubed", opts.retubed.root] + \
        (["--sound"] if opts.sound else []) + (["--opening"] if opts.opening else []) + ["--"] + args


def environment(opts, logs):
    env = dict(os.environ)
    env.pop("RECOMPLAUNCHER_DATA", None)        # saves follow it otherwise
    env["RETUBED_NO_CONSOLE"] = "1"
    env["RETUBED_LOGS"] = os.path.abspath(logs)
    env["RETUBED_LOG_STAMP"] = time.strftime("%Y%m%d_%H%M%S")
    env["PYTHONNOUSERSITE"] = "1"
    return env


class Loader:
    """RETUBED's winhttp.dll beside the game program for the run, as Play puts it there with mods on"""

    def __init__(self, r):
        self.r = r
        self.placed = None

    def place(self):
        kept = self.r.kept_winhttp
        where = os.path.dirname(self.r.game_exe)
        dst = os.path.join(where, "winhttp.dll")
        if not os.path.isfile(kept):
            raise ToolError(f"{kept} is missing. Turn mods on once in RETUBED's Mods page, then try again.", 2)
        if os.path.isfile(dst):
            if _same(dst, kept):
                return "there"
            raise ToolError(f"{dst} is not RETUBED's. Remove it, then try again.", 2)
        shutil.copyfile(kept, dst + ".tmp")
        os.replace(dst + ".tmp", dst)
        self.placed = dst
        return "placed"

    def restore(self):
        if self.placed:
            try:
                os.remove(self.placed)
            except OSError:
                pass
            self.placed = None


def _same(a, b):
    try:
        if os.path.getsize(a) != os.path.getsize(b):
            return False
        with open(a, "rb") as f, open(b, "rb") as g:
            return f.read() == g.read()
    except OSError:
        return False


def end_all(proc, job, known, wait=30):
    """ends what the runner started, in every case: the started process, everything in its job, and every process
    seen below it (a process the job missed, or one left when its parent ended). Returns the pids still running"""
    if proc is not None:
        known.update(winproc.descendants(proc.pid))
        if proc.poll() is None and not job.handle:
            winproc.kill_tree(proc.pid)
    if job.handle:
        job.terminate(1)
    if proc is not None and proc.poll() is None:
        winproc.terminate(proc.pid)
    for pid, exe in list(known.items()):
        if winproc.alive(pid, exe):
            winproc.terminate(pid)
    end = time.time() + wait
    left = []
    while True:
        left = [pid for pid, exe in known.items() if winproc.alive(pid, exe)]
        if proc is not None and proc.poll() is None:
            left.append(proc.pid)
        if not left or time.time() > end:
            break
        time.sleep(0.25)
    if proc is not None:
        try:
            proc.wait(timeout=1)
        except subprocess.TimeoutExpired:
            pass
    job.close()
    return left


def end_game_program(r, say=print, wait=30, after=15):
    """the game program of that RETUBED folder must be gone before the next run may start: waits for it to close by
    itself, then ends it. The run started only while that program was not running (Retubed.refuse_while_running), so
    every process of it now is this run's own, even one the job and the process tree did not see (a game that starts
    itself again leaves the tree it was started in). -> the pids still running after that"""
    end = time.time() + wait
    while r.game_running() and time.time() < end:
        time.sleep(0.5)
    still = r.game_running()
    if not still:
        return []
    for pid, path in still:
        ok = winproc.terminate(pid)
        say(f"The game (process {pid}) did not close {wait} s after the run: it was ended" + ("" if ok else " (it could not be opened)") + ".")
    end = time.time() + after
    while r.game_running() and time.time() < end:
        time.sleep(0.5)
    return [pid for pid, _ in r.game_running()]


def why_no_results(out, bep, without_tubekit=False):
    """one sentence: why a run left no results file"""
    log = os.path.join(bep, "LogOutput.log")
    if not os.path.isfile(log):
        return "BepInEx did not start in the game (no LogOutput.log): the loader or the game did not run"
    with open(log, encoding="utf-8", errors="replace") as f:
        text = f.read()
    if without_tubekit:
        return "the check without TubeKit wrote no results (see LogOutput.log)"
    if "TubeKit" not in text:
        return "TubeKit did not load (see LogOutput.log)"
    if "self-test armed" not in text and "self-test not started" in text:
        line = next((ln for ln in text.splitlines() if "self-test not started" in ln), "")
        return line.split("] ", 1)[-1].strip() or "the self-test was not started"
    return "the game ended before the self-test wrote its results (see LogOutput.log)"


def run(opts, say=print):
    """runs one suite -> (exit status, the run's summary dict)"""
    r = opts.retubed
    opts.mods = [os.path.abspath(m) for m in opts.mods]
    opts.config = [os.path.abspath(c) for c in opts.config]
    if opts.fake_game:
        opts.fake_game = os.path.abspath(opts.fake_game)
    if opts.tubekit:
        opts.tubekit = os.path.abspath(opts.tubekit)
    if opts.saves:
        opts.saves = os.path.abspath(opts.saves)
    if opts.listing:
        opts.request = opts.request or "content listing"
        guid, suite = "content", "listing"
    elif opts.sheets:
        opts.request = opts.request or "template sheets"
        guid, suite = "templates", "sheets"
    elif opts.hands is not None:
        opts.request = opts.request or "hand sheet"
        guid, suite = "hands", "sheet"
    elif opts.items is not None:
        opts.request = opts.request or "item sheet"
        guid, suite = "items", "sheet"
    elif not opts.request or ":" not in opts.request:
        raise ToolError("Give the suite as <mod GUID>:<suite>.", 2)
    else:
        guid, suite = opts.request.rsplit(":", 1)
    if not (opts.listing or opts.sheets or opts.hands is not None or opts.items is not None) and not SUITE_RX.match(suite):
        raise ToolError(f"{suite}: a suite's name is letters, digits, hyphens, and underscores.", 2)
    if not opts.fake_game:
        if not os.path.isfile(r.game_exe):
            raise ToolError(f"The game is not set up in {r.root}. Start RETUBED and press Set Up first.", 2)
        r.refuse_while_running("run the test")
        if r.setup_busy():
            raise ToolError("RETUBED is setting up the game in another window. Run the test when it is done.", 2)
    out = os.path.abspath(opts.out)
    os.makedirs(out, exist_ok=True)
    from . import content as C
    from . import templates as T
    from . import hands as HK
    from . import itemsheet as IS
    # a document run (the content listing, the template sheets, the hand sheet, the item sheet) waits for its file
    # instead of a suite's results. Item sheets asked for with the template sheets or the hand sheet are written in the
    # same start of the game, and the run waits for both files
    doc, doc_error = (C, C.ContentError) if opts.listing else (T, T.RunError) if opts.sheets else \
        (HK, HK.RunError) if opts.hands is not None else (IS, IS.RunError) if opts.items is not None else (None, R.ResultsError)
    item_path = os.path.join(os.path.abspath(opts.items["out"]), IS.FILE) if opts.items is not None else None
    if item_path:
        os.makedirs(os.path.dirname(item_path), exist_ok=True)
    res_path = item_path if doc is IS else os.path.join(out, doc.FILE) if doc else os.path.join(out, R.file_name(guid, suite))
    for p in (res_path, os.path.splitext(res_path)[0] + ".txt", os.path.join(out, "run.json"), os.path.join(out, "LogOutput.log"),
              item_path):
        if not p:
            continue
        try:
            os.remove(p)
        except OSError:
            pass
    bep, preloader = stage(opts, os.path.join(out, "_stage"))
    userdata = os.path.join(out, "userdata")
    rmtree(userdata)
    if opts.saves:
        shutil.copytree(opts.saves, userdata)
    os.makedirs(userdata, exist_ok=True)
    logs = os.path.join(out, "logs")
    os.makedirs(logs, exist_ok=True)
    loader = Loader(r)
    if not opts.fake_game:
        loader.place()
    cmd = command(opts, game_args(opts, preloader, userdata))
    env = environment(opts, logs)
    say(f"{'the content listing' if opts.listing else 'the template sheets' if opts.sheets else 'the hand sheet' if opts.hands is not None else 'the item sheet' if opts.items is not None else 'self-test ' + opts.request}: "
        "starting the game on the desktop "
        f"(results in {out})")
    t0 = time.time()
    job = winproc.Job()
    before = winproc.foreground()
    timed_out = False
    moved = set()
    known = {}                  # every process seen below the one the runner started: {pid: exe name}
    proc = None
    try:
        with open(os.path.join(logs, "start.log"), "w", encoding="utf-8") as start_log:
            flags = subprocess.CREATE_NEW_PROCESS_GROUP if winproc.WINDOWS else 0
            proc = subprocess.Popen(cmd, env=env, stdout=start_log, stderr=subprocess.STDOUT, stdin=subprocess.DEVNULL,
                                    creationflags=flags, cwd=out)
            in_job = job.add(proc)
            done_at = None
            while True:
                known.update(winproc.descendants(proc.pid))
                if proc.poll() is not None:
                    break
                now = time.time()
                if now - t0 > opts.timeout:
                    timed_out = True
                    break
                if done_at is None:
                    try:
                        if (doc.read(res_path) if doc else R.read(res_path).complete) and (doc is IS or not item_path or IS.read(item_path)):
                            done_at = now
                    except (R.ResultsError, doc_error, IS.RunError):
                        pass
                elif now - done_at > GRACE and not opts.keep:
                    break
                if opts.window != "normal":
                    for h in winproc.windows_of(job.pids() if in_job else list(known)):
                        if h not in moved:
                            moved.add(h)
                            if winproc.put_aside(h, opts.window):
                                winproc.give_focus_back(before)
                time.sleep(0.5)
    except KeyboardInterrupt:
        say("stopped: the game is closed")
        timed_out = True
    finally:
        left = end_all(proc, job, known)
        loader.restore()
    seconds = time.time() - t0
    if os.path.isfile(os.path.join(bep, "LogOutput.log")):
        shutil.copy2(os.path.join(bep, "LogOutput.log"), os.path.join(out, "LogOutput.log"))
    summary = {"request": opts.request, "seconds": round(seconds, 1), "timed_out": timed_out,
               "game_exit": proc.returncode if proc is not None else None, "results": res_path, "out": out,
               "left_running": left}
    if not opts.fake_game and not left:
        summary["left_running"] = end_game_program(r, say)
    if summary["left_running"]:
        say(f"The game could not be ended (process {', '.join(map(str, summary['left_running']))}). End it in Task "
            "Manager before the next test.")
    if doc:
        try:
            data = doc.read(res_path)
            if opts.listing:
                n = sum(len(v) for v in (data.get("kinds") or {}).values())
                reason = f"{n} IDs of {len(data.get('kinds') or {})} kinds"
            elif opts.hands is not None:
                reason = HK.summary(data)
            elif opts.sheets:
                reason = T.summary(data)
            else:
                reason = IS.summary(data)
            if item_path and doc is not IS:
                reason += ", " + IS.summary(IS.read(item_path))
            summary.update(passed=True, reason=reason, checks_passed=0, checks_failed=0)
        except (doc_error, IS.RunError) as e:
            why = why_no_results(out, bep) if str(e) in ("no " + doc.FILE, "no " + IS.FILE) else str(e)
            summary.update(passed=False, reason=(f"the game ran {seconds:.0f} s and was stopped by the runner, {why}"
                                                 if timed_out else why), checks_passed=0, checks_failed=0)
        write_json(os.path.join(out, "run.json"), summary)
        say(("DONE" if summary["passed"] else "FAILED") + f" {opts.request}: {summary['reason']} ({seconds:.0f} s)")
        return (0 if summary["passed"] else 1), summary
    try:
        res = R.read(res_path)
    except R.ResultsError as e:
        res = None
        why = why_no_results(out, bep, opts.without_tubekit) if str(e) == "no results file" else str(e)
        reason = f"the game ran {seconds:.0f} s and was stopped by the runner, {why}" if timed_out else why
        summary.update(passed=False, reason=reason, checks_passed=0, checks_failed=0)
    if res is not None:
        ok, sentence = res.verdict()
        if timed_out and not res.complete:
            sentence = f"stopped after {opts.timeout:.0f} s, {sentence}"
        n_ok = sum(1 for c in res.checks if c.get("ok"))
        summary.update(passed=ok, reason=sentence, checks_passed=n_ok, checks_failed=len(res.failed_checks),
                       end=res["end"], focus_unpauses=res["focus_unpauses"])
        if not opts.quiet:
            for ln in R.describe(res):
                say(ln)
    write_json(os.path.join(out, "run.json"), summary)
    say(("PASS" if summary["passed"] else "FAIL") + f" {opts.request}: {summary['reason']} ({seconds:.0f} s)")
    return (0 if summary["passed"] else 1), summary


def guid_of(mod, r):
    """the plugin GUID of a mod (folder, zip, or DLL) from its DLL's metadata"""
    from . import dllmeta
    dlls = []
    tmp = None
    if os.path.isdir(mod):
        dlls = glob.glob(os.path.join(mod, "**", "*.dll"), recursive=True)
    elif mod.lower().endswith(".dll"):
        dlls = [mod]
    elif mod.lower().endswith(".zip"):
        import tempfile
        tmp = tempfile.mkdtemp(prefix="tk_guid_")
        with zipfile.ZipFile(mod) as z:
            for n in z.namelist():
                if n.lower().endswith(".dll") and ".." not in n:
                    z.extract(n, tmp)
        dlls = glob.glob(os.path.join(tmp, "**", "*.dll"), recursive=True)
    try:
        for d in sorted(dlls):
            try:
                info = dllmeta.read(d, r)
            except ToolError:
                continue
            for p in info["plugins"]:
                if p["guid"] != "retubed.tubekit":
                    return p["guid"]
    finally:
        if tmp:
            rmtree(tmp)
    raise ToolError(f"{mod}: no BepInEx plugin found in it. Give the suite as <mod GUID>:<suite>.", 2)
