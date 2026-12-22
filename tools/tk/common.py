"""Small helpers every tool uses: the error a tool stops with, atomic writes, versions, and names."""
import json
import os
import re
import shutil

# the Mods page's rule for a zip's name, Author-Name-Version (RETUBED's modman.THUNDERSTORE_NAME)
NAME_PART = re.compile(r"^[A-Za-z0-9_]+$")
VERSION_RX = re.compile(r"^\d+\.\d+\.\d+$")
GUID_RX = re.compile(r"^[A-Za-z0-9_.\-]{3,120}$")
SUITE_RX = re.compile(r"^[A-Za-z0-9_\-]{1,80}$")


class ToolError(Exception):
    """a tool cannot go on: the message is one or more lines for the person, and the exit code"""

    def __init__(self, message, code=1):
        super().__init__(message)
        self.code = code


def version_tuple(v):
    """'1.2.3' -> (1, 2, 3); anything else -> None"""
    m = re.match(r"^\s*v?(\d+)(?:\.(\d+))?(?:\.(\d+))?(?:\.(\d+))?", str(v or ""))
    if not m:
        return None
    return tuple(int(x or 0) for x in m.groups()[:3])


def version_at_least(have, need):
    a, b = version_tuple(have), version_tuple(need)
    return a is not None and b is not None and a >= b


def write_text(path, text):
    """writes a text file whole: to a .tmp file, then over the old one"""
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    tmp = path + ".tmp"
    with open(tmp, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    os.replace(tmp, path)


def write_json(path, data):
    write_text(path, json.dumps(data, indent=2) + "\n")


def read_json(path):
    with open(path, encoding="utf-8-sig") as f:
        return json.load(f)


def rmtree(path):
    """removes a folder, read-only files included; never raises"""
    def onerr(func, p, _):
        try:
            os.chmod(p, 0o666)
            func(p)
        except OSError:
            pass
    if os.path.isdir(path):
        shutil.rmtree(path, onerror=onerr)


def is_link(path):
    """a symbolic link or another reparse point (a junction): never followed, never shipped"""
    try:
        if os.path.islink(path):
            return True
        st = os.lstat(path)
        return bool(getattr(st, "st_file_attributes", 0) & 0x400)
    except OSError:
        return False


def cs_string(s):
    """a C# string literal"""
    out = ['"']
    for c in str(s):
        if c == "\\":
            out.append("\\\\")
        elif c == '"':
            out.append('\\"')
        elif c == "\n":
            out.append("\\n")
        elif c == "\r":
            out.append("\\r")
        elif c == "\t":
            out.append("\\t")
        elif ord(c) < 0x20:
            out.append("\\u%04x" % ord(c))
        else:
            out.append(c)
    out.append('"')
    return "".join(out)


def plain_name(s):
    """'My Mod' -> 'MyMod': letters and digits only, never starting with a digit"""
    n = re.sub(r"[^A-Za-z0-9]", "", s or "")
    if not n:
        n = "Mod"
    if n[0].isdigit():
        n = "Mod" + n
    return n
