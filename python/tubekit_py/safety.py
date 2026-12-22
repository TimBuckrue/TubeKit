"""Reading a mod's files as data, and only as data.

- Nothing from a mod is ever imported, loaded as code, or run. Its DLLs are listed by name only.
- A folder is walked without following links, with limits on the number of files and their size.
- A zip (a Thunderstore package, a .deli file) is read in memory. A member with an absolute path, a drive, or ".." is
  refused. Nothing is unpacked to disk.
- Files that can hold the author's own paths or settings (project configs, build profiles) are never copied into any
  output. Only converted content is written.
"""
import os
import zipfile

MAX_FILES = 20000
MAX_TOTAL = 8 << 30
MAX_MEMBER = 2 << 30


class UnsafeInput(ValueError):
    pass


def member_ok(name):
    n = name.replace("\\", "/")
    if not n or n.startswith("/") or (len(n) > 1 and n[1] == ":") or any(p == ".." for p in n.split("/")):
        return False
    return True


class ZipSource:
    """a zip read in memory: names() and read(name)"""

    def __init__(self, path, data=None):
        import io
        self.origin = path
        self.z = zipfile.ZipFile(io.BytesIO(data) if data is not None else path)
        total, count = 0, 0
        self.members = {}
        for info in self.z.infolist():
            if info.is_dir():
                continue
            if not member_ok(info.filename):
                raise UnsafeInput(f"{os.path.basename(path)} holds an unsafe path ({info.filename}). It is not read.")
            count += 1
            total += info.file_size
            if info.file_size > MAX_MEMBER or count > MAX_FILES or total > MAX_TOTAL:
                raise UnsafeInput(f"{os.path.basename(path)} is larger than this tool reads")
            self.members[info.filename.replace("\\", "/")] = info

    def names(self):
        return list(self.members)

    def read(self, name):
        return self.z.read(self.members[name])

    def head(self, name, n=64):
        with self.z.open(self.members[name]) as f:
            return f.read(n)

    def size(self, name):
        return self.members[name].file_size

    def path(self, name):
        return None


class FolderSource:
    """a folder walked without links: names() relative with forward slashes, read(name), path(name)"""

    def __init__(self, root):
        self.root = os.path.abspath(root)
        self.files = {}
        total = 0
        for d, dirs, names in os.walk(self.root, followlinks=False):
            dirs[:] = [x for x in dirs if not os.path.islink(os.path.join(d, x))]
            for n in names:
                p = os.path.join(d, n)
                if os.path.islink(p):
                    continue
                rel = os.path.relpath(p, self.root).replace("\\", "/")
                self.files[rel] = p
                total += os.path.getsize(p)
                if len(self.files) > MAX_FILES or total > MAX_TOTAL:
                    raise UnsafeInput(f"{self.root} holds more than this tool reads")

    def names(self):
        return list(self.files)

    def read(self, name):
        with open(self.files[name], "rb") as f:
            return f.read()

    def head(self, name, n=64):
        with open(self.files[name], "rb") as f:
            return f.read(n)

    def size(self, name):
        return os.path.getsize(self.files[name])

    def path(self, name):
        return self.files[name]


def open_source(path):
    """a FolderSource or ZipSource for a mod's folder, a zip, or a .deli file (a zip by another name)"""
    p = os.path.abspath(path)
    if os.path.isdir(p):
        return FolderSource(p)
    if os.path.isfile(p) and zipfile.is_zipfile(p):
        return ZipSource(p)
    raise UnsafeInput(f"{p} is not a folder or a zip")


def nested_zips(src):
    """[(name, ZipSource)] of zips inside a source (a .deli inside a Thunderstore package), one level deep"""
    out = []
    for n in src.names():
        if n.lower().endswith((".deli", ".zip")):
            try:
                if src.head(n, 4) == b"PK\x03\x04":
                    out.append((n, ZipSource(n, src.read(n))))
            except (UnsafeInput, zipfile.BadZipFile):
                continue
    return out
