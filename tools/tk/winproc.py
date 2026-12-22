"""Windows process helpers on ctypes (standard library only): which programs run from a folder, a job object that ends
the whole tree of a program the runner started and nothing else, and moving a test game's windows out of the way.
Every call does nothing off Windows."""
import ctypes
import os
import sys

WINDOWS = sys.platform == "win32"

if WINDOWS:
    from ctypes import wintypes

    k32 = ctypes.WinDLL("kernel32", use_last_error=True)
    u32 = ctypes.WinDLL("user32", use_last_error=True)

    TH32CS_SNAPPROCESS = 0x2
    PROCESS_QUERY_LIMITED_INFORMATION = 0x1000
    INVALID_HANDLE = ctypes.c_void_p(-1).value

    class PROCESSENTRY32W(ctypes.Structure):
        _fields_ = [("dwSize", wintypes.DWORD), ("cntUsage", wintypes.DWORD), ("th32ProcessID", wintypes.DWORD),
                    ("th32DefaultHeapID", ctypes.c_size_t), ("th32ModuleID", wintypes.DWORD),
                    ("cntThreads", wintypes.DWORD), ("th32ParentProcessID", wintypes.DWORD),
                    ("pcPriClassBase", ctypes.c_long), ("dwFlags", wintypes.DWORD),
                    ("szExeFile", ctypes.c_wchar * 260)]

    k32.CreateToolhelp32Snapshot.restype = wintypes.HANDLE
    k32.CreateToolhelp32Snapshot.argtypes = [wintypes.DWORD, wintypes.DWORD]
    k32.Process32FirstW.argtypes = [wintypes.HANDLE, ctypes.POINTER(PROCESSENTRY32W)]
    k32.Process32NextW.argtypes = [wintypes.HANDLE, ctypes.POINTER(PROCESSENTRY32W)]
    k32.OpenProcess.restype = wintypes.HANDLE
    k32.OpenProcess.argtypes = [wintypes.DWORD, wintypes.BOOL, wintypes.DWORD]
    k32.QueryFullProcessImageNameW.argtypes = [wintypes.HANDLE, wintypes.DWORD, wintypes.LPWSTR,
                                               ctypes.POINTER(wintypes.DWORD)]
    k32.CloseHandle.argtypes = [wintypes.HANDLE]
    k32.CreateJobObjectW.restype = wintypes.HANDLE
    k32.CreateJobObjectW.argtypes = [ctypes.c_void_p, wintypes.LPCWSTR]
    k32.AssignProcessToJobObject.argtypes = [wintypes.HANDLE, wintypes.HANDLE]
    k32.TerminateJobObject.argtypes = [wintypes.HANDLE, wintypes.UINT]
    k32.SetInformationJobObject.argtypes = [wintypes.HANDLE, ctypes.c_int, ctypes.c_void_p, wintypes.DWORD]
    k32.QueryInformationJobObject.argtypes = [wintypes.HANDLE, ctypes.c_int, ctypes.c_void_p, wintypes.DWORD,
                                              ctypes.c_void_p]
    u32.SetWindowPos.argtypes = [wintypes.HWND, wintypes.HWND, ctypes.c_int, ctypes.c_int, ctypes.c_int, ctypes.c_int,
                                 wintypes.UINT]
    u32.ShowWindow.argtypes = [wintypes.HWND, ctypes.c_int]
    u32.GetForegroundWindow.restype = wintypes.HWND
    u32.SetForegroundWindow.argtypes = [wintypes.HWND]


def processes():
    """[(pid, parent pid, exe file name)] of every process"""
    if not WINDOWS:
        return []
    snap = k32.CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0)
    if not snap or snap == INVALID_HANDLE:
        return []
    out = []
    try:
        e = PROCESSENTRY32W()
        e.dwSize = ctypes.sizeof(PROCESSENTRY32W)
        ok = k32.Process32FirstW(snap, ctypes.byref(e))
        while ok:
            out.append((e.th32ProcessID, e.th32ParentProcessID, e.szExeFile))
            ok = k32.Process32NextW(snap, ctypes.byref(e))
    finally:
        k32.CloseHandle(snap)
    return out


def image_path(pid):
    """the full path of a process's program, or None when it cannot be read"""
    if not WINDOWS:
        return None
    h = k32.OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, False, pid)
    if not h:
        return None
    try:
        buf = ctypes.create_unicode_buffer(32768)
        n = wintypes.DWORD(len(buf))
        if k32.QueryFullProcessImageNameW(h, 0, buf, ctypes.byref(n)):
            return buf.value
        return None
    finally:
        k32.CloseHandle(h)


def _real(path):
    """a file's path for comparing: through folder links to where the file is, since Windows names a running program
    by its real place and a RETUBED folder may be reached through a link"""
    try:
        return os.path.normcase(os.path.realpath(path))
    except OSError:
        return os.path.normcase(os.path.abspath(path))


def running(paths):
    """[(pid, path)] of the processes whose program is one of these files"""
    want = {_real(p) for p in paths}
    names = {os.path.basename(p).lower() for p in paths} | {os.path.basename(p) for p in want}
    out = []
    for pid, _, exe in processes():
        if exe.lower() not in names:
            continue
        p = image_path(pid)
        if p and _real(p) in want:
            out.append((pid, p))
    return out


class Job:
    """a Windows job object: every process put into it, and every process those start, ends with terminate(), or when
    this runner itself ends (kill on close). Nothing outside it is touched."""

    def __init__(self):
        self.handle = None
        if not WINDOWS:
            return
        h = k32.CreateJobObjectW(None, None)
        if not h:
            return

        class BASIC(ctypes.Structure):
            _fields_ = [("PerProcessUserTimeLimit", ctypes.c_int64), ("PerJobUserTimeLimit", ctypes.c_int64),
                        ("LimitFlags", wintypes.DWORD), ("MinimumWorkingSetSize", ctypes.c_size_t),
                        ("MaximumWorkingSetSize", ctypes.c_size_t), ("ActiveProcessLimit", wintypes.DWORD),
                        ("Affinity", ctypes.c_size_t), ("PriorityClass", wintypes.DWORD),
                        ("SchedulingClass", wintypes.DWORD)]

        class IO(ctypes.Structure):
            _fields_ = [(n, ctypes.c_uint64) for n in ("r", "w", "o", "rb", "wb", "ob")]

        class EXT(ctypes.Structure):
            _fields_ = [("Basic", BASIC), ("Io", IO), ("ProcessMemoryLimit", ctypes.c_size_t),
                        ("JobMemoryLimit", ctypes.c_size_t), ("PeakProcessMemoryUsed", ctypes.c_size_t),
                        ("PeakJobMemoryUsed", ctypes.c_size_t)]

        info = EXT()
        info.Basic.LimitFlags = 0x2000          # JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
        if not k32.SetInformationJobObject(h, 9, ctypes.byref(info), ctypes.sizeof(info)):
            k32.CloseHandle(h)
            return
        self.handle = h

    def add(self, popen):
        """puts a started process (subprocess.Popen) into the job. False when that is not possible"""
        if not self.handle:
            return False
        ph = getattr(popen, "_handle", None)
        return bool(ph and k32.AssignProcessToJobObject(self.handle, int(ph)))

    def pids(self):
        """the process ids now in the job"""
        if not self.handle:
            return []

        class LIST(ctypes.Structure):
            _fields_ = [("Assigned", wintypes.DWORD), ("InList", wintypes.DWORD), ("Ids", ctypes.c_size_t * 256)]

        lst = LIST()
        if not k32.QueryInformationJobObject(self.handle, 3, ctypes.byref(lst), ctypes.sizeof(lst), None):
            return []
        return [int(lst.Ids[i]) for i in range(min(lst.InList, 256))]

    def terminate(self, code=1):
        if self.handle:
            k32.TerminateJobObject(self.handle, code)

    def close(self):
        if self.handle:
            k32.CloseHandle(self.handle)
            self.handle = None


def descendants(root):
    """{pid: exe name} of every process below root now (children, their children, ...)"""
    procs = processes()
    kids = {}
    for pid, ppid, exe in procs:
        kids.setdefault(ppid, []).append((pid, exe))
    out, todo = {}, [root]
    while todo:
        p = todo.pop()
        for c, exe in kids.get(p, []):
            if c not in out and c != root:
                out[c] = exe
                todo.append(c)
    return out


def alive(pid, exe=None):
    """the process runs (and, when given, its program has this file name)"""
    for p, _, e in processes():
        if p == pid:
            return exe is None or e.lower() == exe.lower()
    return False


def terminate(pid, code=1):
    """ends one process at once (TerminateProcess). False when it could not be opened"""
    if not WINDOWS:
        return False
    h = k32.OpenProcess(0x0001 | PROCESS_QUERY_LIMITED_INFORMATION, False, pid)   # PROCESS_TERMINATE
    if not h:
        return False
    try:
        k32.TerminateProcess.argtypes = [wintypes.HANDLE, wintypes.UINT]
        return bool(k32.TerminateProcess(h, code))
    finally:
        k32.CloseHandle(h)


def kill_tree(pid):
    """ends a process and every process it started (taskkill), when no job object could be made"""
    if not WINDOWS:
        return
    import subprocess
    subprocess.run(["taskkill", "/PID", str(pid), "/T", "/F"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)


def monitors():
    """[(left, top, right, bottom, primary)] of every monitor's work area"""
    if not WINDOWS:
        return []
    out = []

    class RECT(ctypes.Structure):
        _fields_ = [("l", ctypes.c_long), ("t", ctypes.c_long), ("r", ctypes.c_long), ("b", ctypes.c_long)]

    class MI(ctypes.Structure):
        _fields_ = [("cbSize", wintypes.DWORD), ("rcMonitor", RECT), ("rcWork", RECT), ("dwFlags", wintypes.DWORD)]

    proto = ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HMONITOR, wintypes.HDC, ctypes.POINTER(RECT), wintypes.LPARAM)

    def cb(hmon, hdc, rect, lp):
        mi = MI()
        mi.cbSize = ctypes.sizeof(MI)
        if u32.GetMonitorInfoW(hmon, ctypes.byref(mi)):
            w = mi.rcWork
            out.append((w.l, w.t, w.r, w.b, bool(mi.dwFlags & 1)))
        return True

    u32.EnumDisplayMonitors(None, None, proto(cb), 0)
    return out


def windows_of(pids):
    """[hwnd] of the visible top-level windows of these processes"""
    if not WINDOWS or not pids:
        return []
    want = set(pids)
    found = []
    proto = ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)

    def cb(h, lp):
        pid = wintypes.DWORD()
        u32.GetWindowThreadProcessId(h, ctypes.byref(pid))
        if pid.value in want and u32.IsWindowVisible(h):
            found.append(h)
        return True

    u32.EnumWindows(proto(cb), 0)
    return found


def put_aside(hwnd, mode):
    """'aside': to a monitor that is not the main one, without taking focus. 'minimized': minimized without focus.
    Returns what was done, or None"""
    if not WINDOWS:
        return None
    if mode == "minimized":
        u32.ShowWindow(hwnd, 7)                      # SW_SHOWMINNOACTIVE
        return "minimized"
    if mode == "aside":
        others = [m for m in monitors() if not m[4]]
        if not others:
            return None
        left, top = others[0][0], others[0][1]
        u32.SetWindowPos(hwnd, None, left + 40, top + 40, 0, 0, 0x1 | 0x4 | 0x10)   # no size, no z-order, no focus
        return "moved to another monitor"
    return None


def foreground():
    return u32.GetForegroundWindow() if WINDOWS else None


def give_focus_back(hwnd):
    """asks Windows to give the focus back to a window. Windows may refuse: then nothing happens"""
    if WINDOWS and hwnd:
        try:
            u32.SetForegroundWindow(hwnd)
        except (OSError, ctypes.ArgumentError):
            pass
