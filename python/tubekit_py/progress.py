"""What a long conversion needs around it: the progress lines a game task reads, a log file, the watch that ends the
conversion when the game ends, the lock on the output folder, the free-space check, and the exit codes.

The protocol (TubeKit's Tasks module reads it). Each line starts with the tag, "@@TK " by
default:

    @@TK say <text>                               a line for the player
    @@TK warn <text>                              a warning for the player
    @@TK stage <from %> <to %> <seconds> <name>   a stage begins: its share of the bar and its usual length
    @@TK fail <reason>                            why it failed, one sentence
    @@TK done <seconds>                           it finished

Every other line on standard output goes to the task's log file.
"""
import os
import sys
import threading
import time

# Exit codes. The numbers are those the original mod's extractor has always used, so its plugin's messages stay right.
EXIT_OK = 0
EXIT_BAD_ARGS = 1
EXIT_SOURCE_NOT_FOUND = 2      # the first game, or a source file, is not there
EXIT_FAILED = 3                # reading or converting failed
EXIT_NOT_VERIFIED = 4          # the result did not pass its check
EXIT_PARENT_ENDED = 5          # the game ended, so the conversion stopped
EXIT_BAD_OUT = 6               # the output folder cannot be used
EXIT_LOCKED = 7                # another program is writing the output folder
EXIT_NO_SPACE = 8              # not enough free disk space

EXIT_MESSAGES = {
    EXIT_OK: "done",
    EXIT_BAD_ARGS: "the command line or the recipe is wrong",
    EXIT_SOURCE_NOT_FOUND: "a source was not found",
    EXIT_FAILED: "the conversion failed",
    EXIT_NOT_VERIFIED: "the converted files did not pass their check",
    EXIT_PARENT_ENDED: "the game ended, so the conversion stopped",
    EXIT_BAD_OUT: "the output folder cannot be used",
    EXIT_LOCKED: "another program is writing the output folder",
    EXIT_NO_SPACE: "there is not enough free disk space",
}

DEFAULT_TAG = "@@TK"


class Progress:
    """The protocol writer. stages: [(log line prefix, stage name, usual seconds)]. A stage begins when the log shows
    a line that starts with its prefix (seen), or when begin(name) is called. The percent of each stage is its share
    of the usual total. Nothing is printed unless on is true (the --progress option)."""

    def __init__(self, stages=(), on=False, tag=DEFAULT_TAG, out=None):
        self.on = on
        self.tag = (tag or DEFAULT_TAG).rstrip() + " "
        self.out = out or (lambda line: print(line, flush=True))
        self.stages = list(stages)
        total = float(sum(s[2] for s in self.stages)) or 1.0
        self.marks, acc = [], 0.0
        for s in self.stages:
            self.marks.append((round(acc * 100 / total), round((acc + s[2]) * 100 / total)))
            acc += s[2]
        self.i = -1
        self.t0 = time.time()

    def emit(self, verb, text=""):
        if self.on:
            self.out(f"{self.tag}{verb} {text}".rstrip())

    def _start(self, j):
        self.i = j
        a, b = self.marks[j]
        self.emit("stage", f"{a} {b} {self.stages[j][2]} {self.stages[j][1]}")

    def seen(self, msg):
        """a log line: a later stage begins when the line starts with its prefix"""
        for j in range(self.i + 1, len(self.stages)):
            if self.stages[j][0] and msg.startswith(self.stages[j][0]):
                self._start(j)
                return

    def begin(self, name):
        """a stage by its name (for code that knows where it is)"""
        for j in range(self.i + 1, len(self.stages)):
            if self.stages[j][1] == name:
                self._start(j)
                return

    def say(self, text):
        self.emit("say", text)

    def warn(self, text):
        self.emit("warn", text)

    def fail(self, reason):
        self.emit("fail", reason)

    def done(self):
        self.emit("done", f"{time.time() - self.t0:.0f}")


class RunLog:
    """A log file plus the console, with the protocol behind say and warn. log() lines are timestamped; the progress
    stages follow the log's lines. faulthandler writes a native crash's stack into the file."""

    def __init__(self, path=None, progress=None, append=False, echo=True):
        self.progress = progress or Progress()
        self.echo = echo
        self.warnings = []
        self.f = None
        if path:
            os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
            self.f = open(path, "a" if append else "w", encoding="utf-8")
            import faulthandler
            faulthandler.enable(file=self.f)

    def log(self, msg):
        line = time.strftime("%H:%M:%S ") + str(msg)
        if self.echo:
            print(line, flush=True)
        if self.f:
            self.f.write(line + "\n")
            self.f.flush()
        self.progress.seen(str(msg))

    __call__ = log

    def say(self, msg):
        self.log(msg)
        self.progress.say(msg)

    def warn(self, msg):
        self.warnings.append(msg)
        self.log("WARNING: " + msg)
        self.progress.warn(msg)

    def trace(self, msg):
        """a breadcrumb in the file only, flushed before a call into a native decoder"""
        if self.f:
            self.f.write(msg + "\n")
            self.f.flush()

    def close(self):
        if self.f:
            try:
                import faulthandler
                faulthandler.disable()
            except Exception:
                pass
            self.f.close()
            self.f = None


def watch_parent(pid, log=print, on_end=None):
    """ends this process with EXIT_PARENT_ENDED when process pid ends: a conversion the game started stops with the
    game. on_end, when given, runs instead (tests). Returns True when the watch is set."""
    if not pid:
        return False
    end = on_end or (lambda: os._exit(EXIT_PARENT_ENDED))
    if sys.platform == "win32":
        import ctypes
        k = ctypes.windll.kernel32
        k.OpenProcess.restype = ctypes.c_void_p
        k.OpenProcess.argtypes = (ctypes.c_uint32, ctypes.c_int, ctypes.c_uint32)
        k.WaitForSingleObject.argtypes = (ctypes.c_void_p, ctypes.c_uint32)
        h = k.OpenProcess(0x00100000, 0, int(pid))          # SYNCHRONIZE
        if not h:
            log(f"The process {pid} could not be watched. The conversion goes on without the watch.")
            return False

        def wait():
            k.WaitForSingleObject(h, 0xFFFFFFFF)
            end()
    else:
        def alive():
            try:
                os.kill(int(pid), 0)
                return True
            except OSError:
                return False
        if not alive():
            log(f"The process {pid} is not running. The conversion goes on without the watch.")
            return False

        def wait():
            while alive():
                time.sleep(1.0)
            end()
    threading.Thread(target=wait, daemon=True, name="tubekit-parent-watch").start()
    return True


class Lock:
    """<folder>.lock, held while the conversion writes the folder. The game opens the same file unshared while its
    task runs (TubeKit's CacheFolder.TryLock), so the two never write at once, and two converters exclude each other
    through a byte lock. The system releases it when the process ends."""

    def __init__(self, f):
        self.f = f

    def release(self):
        if self.f is None:
            return
        try:
            if sys.platform == "win32":
                import msvcrt
                self.f.seek(0)
                msvcrt.locking(self.f.fileno(), msvcrt.LK_UNLCK, 1)
            else:
                import fcntl
                fcntl.flock(self.f.fileno(), fcntl.LOCK_UN)
        except OSError:
            pass
        self.f.close()
        self.f = None

    def __enter__(self):
        return self

    def __exit__(self, *a):
        self.release()


def lock_path(out):
    return os.path.abspath(out).rstrip("\\/") + ".lock"


def take_lock(out):
    """a Lock on <out>.lock, or None when another program holds it"""
    p = lock_path(out)
    os.makedirs(os.path.dirname(p) or ".", exist_ok=True)
    try:
        f = open(p, "a+b")
    except PermissionError:
        return None                       # the game holds it unshared
    try:
        if sys.platform == "win32":
            import msvcrt
            f.seek(0)
            msvcrt.locking(f.fileno(), msvcrt.LK_NBLCK, 1)
        else:
            import fcntl
            fcntl.flock(f.fileno(), fcntl.LOCK_EX | fcntl.LOCK_NB)
    except OSError:
        f.close()
        return None
    return Lock(f)


def free_space(path):
    """free bytes on the drive of path (the nearest folder that exists)"""
    import shutil
    p = os.path.abspath(path)
    while not os.path.isdir(p):
        parent = os.path.dirname(p)
        if parent == p:
            break
        p = parent
    return shutil.disk_usage(p).free


def joined(items):
    """a, b, and c"""
    items = [str(x) for x in items]
    if not items:
        return ""
    if len(items) == 1:
        return items[0]
    if len(items) == 2:
        return items[0] + " and " + items[1]
    return ", ".join(items[:-1]) + ", and " + items[-1]
