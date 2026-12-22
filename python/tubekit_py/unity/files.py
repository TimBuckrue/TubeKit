"""Opening any Unity file by path or bytes: an asset bundle (UnityFS), a serialized file (a level, sharedassets,
resources.assets), or several at once so references between them resolve. Kept apart from finding the first game:
the same calls open the first game's files and a first-game mod's own bundles.

Safe input: a path must be a regular file (not a link), not larger than the limit, and start like a Unity file.
UnityPy parses it as data. Nothing in it is run."""
import os
import struct

MAX_FILE = 4 << 30            # 4 GB: larger than any first-game bundle or level


class NotUnityFile(ValueError):
    pass


def peek(path, n=64):
    with open(path, "rb") as f:
        return f.read(n)


def kind_of_bytes(head, size=None):
    """'bundle', 'web', 'serialized', or None"""
    if head.startswith(b"UnityFS\0"):
        return "bundle"
    if head.startswith((b"UnityWeb\0", b"UnityRaw\0", b"UnityArchive")):
        return "web"
    if len(head) >= 20:
        # a serialized file: big-endian metadata size, file size, version, data offset
        _, fsize, ver, doff = struct.unpack_from(">IIII", head, 0)
        if 9 <= ver <= 30 and (size is None or fsize == size) and 0 < doff <= (size or doff):
            return "serialized"
    return None


def kind_of(path):
    """the kind of a Unity file at path, or None when it is not one"""
    try:
        size = os.path.getsize(path)
        return kind_of_bytes(peek(path), size)
    except OSError:
        return None


def peek_unity_version(path):
    """the Unity version written in a file's header, or None"""
    try:
        head = peek(path, 256)
    except OSError:
        return None
    if head.startswith(b"UnityFS\0"):
        parts = head[12:].split(b"\0")          # after the magic and the format number: player version, engine version
        return parts[1].decode("ascii", "replace") if len(parts) > 1 else None
    if kind_of_bytes(head, None) == "serialized":
        ver = struct.unpack_from(">I", head, 8)[0]
        off = 20 if ver >= 9 else 0
        if ver >= 22:
            off = 48
        end = head.find(b"\0", off)
        return head[off:end].decode("ascii", "replace") if end > off else None
    return None


def check_path(path, root=None, max_bytes=MAX_FILE):
    """the absolute path when it is a readable Unity file inside root (when given); raises NotUnityFile with the
    reason otherwise"""
    p = os.path.abspath(path)
    if root is not None:
        r = os.path.abspath(root)
        if os.path.commonpath([os.path.normcase(p), os.path.normcase(r)]) != os.path.normcase(r):
            raise NotUnityFile(f"{os.path.basename(p)} is outside the folder it was looked for in")
    if os.path.islink(p):
        raise NotUnityFile(f"{p} is a link. Give the file itself.")
    if not os.path.isfile(p):
        raise NotUnityFile(f"{p} is not there")
    if os.path.getsize(p) > max_bytes:
        raise NotUnityFile(f"{p} is larger than {max_bytes >> 20} MB")
    if kind_of(p) is None:
        raise NotUnityFile(f"{p} is not a Unity file")
    return p


class Source:
    """Unity files opened together: env (UnityPy's Environment), files ({lower-case name: SerializedFile}), main (the
    name of the first serialized file), and info about each opened file (kind, Unity version, no local path)."""

    def __init__(self, env, files, main, info):
        self.env, self.files, self.main, self.info = env, files, main, info

    def level(self, name=None):
        from .level import Level
        return Level(self.files, name or self.main)

    @property
    def unity_version(self):
        for i in self.info:
            if i.get("unity"):
                return i["unity"]
        return None


def _serialized(env):
    """{lower-case name: SerializedFile} of every serialized file in an environment, bundles opened"""
    out = []

    def visit(f):
        if hasattr(f, "objects") and hasattr(f, "externals"):
            out.append(f)
        for sub in (getattr(f, "files", None) or {}).values():
            if sub is not f:
                visit(sub)
    for f in env.files.values():
        visit(f)
    files, order = {}, []
    for f in out:
        if not getattr(f, "name", None) or not hasattr(f, "objects"):
            continue
        k = f.name.replace("\\", "/").split("/")[-1].lower()
        if k not in files:
            files[k] = f
            order.append(k)
    return files, order


def open_paths(paths, root=None, max_bytes=MAX_FILE):
    """opens Unity files by path, together (a mod's data bundle and its prefab bundle, or a level and its shared
    files). Raises NotUnityFile when one is not a Unity file."""
    import UnityPy
    ps = [check_path(p, root, max_bytes) for p in paths]
    env = UnityPy.load(*ps)
    files, order = _serialized(env)
    if not files:
        raise NotUnityFile("no serialized file in " + ", ".join(os.path.basename(p) for p in ps))
    info = [dict(file=os.path.basename(p), kind=kind_of(p), unity=peek_unity_version(p), bytes=os.path.getsize(p)) for p in ps]
    return Source(env, files, order[0], info)


def open_bytes(items, max_bytes=MAX_FILE):
    """opens Unity files from memory: items is [(name, bytes)] (members of a zip read as data)"""
    import UnityPy
    for name, data in items:
        if len(data) > max_bytes:
            raise NotUnityFile(f"{name} is larger than {max_bytes >> 20} MB")
        if kind_of_bytes(data[:64], len(data)) is None:
            raise NotUnityFile(f"{name} is not a Unity file")
    env = UnityPy.Environment()
    for name, data in items:
        env.load_file(data, name=name)
    files, order = _serialized(env)
    if not files:
        raise NotUnityFile("no serialized file in " + ", ".join(n for n, _ in items))
    info = []
    for name, data in items:
        v = None
        if data.startswith(b"UnityFS\0"):
            parts = data[12:256].split(b"\0")
            v = parts[1].decode("ascii", "replace") if len(parts) > 1 else None
        info.append(dict(file=name, kind=kind_of_bytes(data[:64], len(data)), unity=v, bytes=len(data)))
    return Source(env, files, order[0], info)
