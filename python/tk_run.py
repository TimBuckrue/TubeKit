"""TubeKit's Python runner. The game's Tasks module starts every mod script or module through it, on RETUBED's own Python:

    python.exe -E -s -B -u -X utf8 <TubeKit>\\python\\tk_run.py <script> <arguments> [--out <folder>] [--parent-pid <pid>]
    python.exe -E -s -B -u -X utf8 <TubeKit>\\python\\tk_run.py -m <module> <arguments> [--out <folder>] [--parent-pid <pid>]

What it does before the script or module runs:
  - a script: puts the script's own folder first on sys.path, as Python does for any script, and TubeKit's python folder
    second, so `import tubekit_py` works
  - a module: puts the working folder (the mod's folder) first on sys.path, as `python -m` does, and TubeKit's python
    folder second, so a package beside the mod's DLL and `tubekit_py` are both found
  - watches the game's process and ends this process with exit code 5 when the game ends, so a run never outlives the
    game, even when the game crashed. The game is --parent-pid when given, else the environment variable
    TUBEKIT_GAME_PID
  - runs it as __main__ with sys.argv = [script or module path, <arguments>, ...], as Python does

An exception the code does not catch is printed to the log and ends the run with exit code 1, after a protocol line
"<tag>fail <type>: <message>" for the player. The tag is the environment variable TUBEKIT_TAG ("@@TK " by default).
The code's own exit code (sys.exit) is kept.

Only the standard library is used here, so it runs on any Python 3.8 or newer.
"""
import os
import runpy
import sys
import threading
import traceback

EXIT_PARENT_GONE = 5


def watch_parent(pid):
    """ends this process when process pid ends (Windows: WaitForSingleObject, elsewhere: polling)"""
    if pid <= 0:
        return
    if os.name == "nt":
        import ctypes
        k = ctypes.windll.kernel32
        k.OpenProcess.restype = ctypes.c_void_p
        k.OpenProcess.argtypes = (ctypes.c_uint32, ctypes.c_int, ctypes.c_uint32)
        k.WaitForSingleObject.argtypes = (ctypes.c_void_p, ctypes.c_uint32)
        h = k.OpenProcess(0x00100000, 0, pid)          # SYNCHRONIZE
        if not h:
            print(f"tk_run: the game's process {pid} could not be watched", flush=True)
            return

        def wait():
            k.WaitForSingleObject(h, 0xFFFFFFFF)
            os._exit(EXIT_PARENT_GONE)
    else:
        import time

        def wait():
            while True:
                try:
                    os.kill(pid, 0)
                except OSError:
                    os._exit(EXIT_PARENT_GONE)
                time.sleep(1.0)
    threading.Thread(target=wait, daemon=True, name="tk_run parent watch").start()


def parent_pid(args):
    """--parent-pid N in the arguments, else TUBEKIT_GAME_PID, else 0"""
    for i, a in enumerate(args):
        if a == "--parent-pid" and i + 1 < len(args):
            try:
                return int(args[i + 1])
            except ValueError:
                return 0
        if a.startswith("--parent-pid="):
            try:
                return int(a.split("=", 1)[1])
            except ValueError:
                return 0
    try:
        return int(os.environ.get("TUBEKIT_GAME_PID") or 0)
    except ValueError:
        return 0


def put_first(paths):
    for p in reversed(paths):
        if p in sys.path:
            sys.path.remove(p)
        sys.path.insert(0, p)


def main(argv):
    tag = os.environ.get("TUBEKIT_TAG") or "@@TK "
    here = os.path.dirname(os.path.abspath(__file__))
    if len(argv) >= 3 and argv[1] == "-m":
        module, args = argv[2], argv[3:]
        put_first([os.getcwd(), here])
        run = lambda: runpy.run_module(module, run_name="__main__", alter_sys=True)  # noqa: E731
        sys.argv = [module] + args
    elif len(argv) >= 2 and argv[1] != "-m":
        script, args = os.path.abspath(argv[1]), argv[2:]
        if not os.path.isfile(script):
            print(f"{tag}fail the script {script} is missing", flush=True)
            return 2
        put_first([os.path.dirname(script), here])
        run = lambda: runpy.run_path(script, run_name="__main__")  # noqa: E731
        sys.argv = [script] + args
    else:
        print("usage: tk_run.py <script> [arguments] | tk_run.py -m <module> [arguments]", file=sys.stderr)
        return 2
    watch_parent(parent_pid(args))
    try:
        run()
    except SystemExit as e:
        code = e.code
        if code is None:
            return 0
        if isinstance(code, int):
            return code
        print(code, file=sys.stderr, flush=True)
        return 1
    except BaseException as e:  # noqa: BLE001 - every failure becomes one protocol line and exit code 1
        traceback.print_exc()
        sys.stderr.flush()
        msg = " ".join(str(e).split()) or "no message"
        print(f"{tag}fail {type(e).__name__}: {msg}", flush=True)
        return 1
    return 0


if __name__ == "__main__":
    code = main(sys.argv)
    sys.stdout.flush()
    sys.stderr.flush()
    sys.exit(code)
