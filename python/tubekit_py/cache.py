"""Writing converted files: an output folder with atomic writes, a mesh store that keeps each blob once, a texture
store with conversions and pruning, the manifest, and the generic check of a written folder.

The manifest (manifest.json) is what TubeKit's CacheFolder.Check reads in the game, with the original mod's field names so
its existing caches read as they are:
    format       the mod's own cache format number
    extractor    the producer's version (compared with CacheOptions.MinProducer)
    complete     true, written last
    created, source, note, producer, stats as the writer likes
    total_bytes  the sum of the listed files
    files        {relative path: {size, sha256}} of every converted file, run-time files left out
"""
import fnmatch
import hashlib
import json
import os
import re
import time

from .unity import meshes as MS
from .unity import textures as T

RUNTIME_FILES = ("vendo_*.png", "runtime/*")
OWN_FILES = ("manifest.json", "report.json", "convert_log.txt", "extract_log.txt", "tubekit.origin.json")


def r6(v):
    return [round(float(x), 6) for x in v]


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        while True:
            b = f.read(1 << 22)
            if not b:
                break
            h.update(b)
    return h.hexdigest()


def safe_file_name(name, default="file"):
    n = re.sub(r"[^A-Za-z0-9_.-]", "_", name or "").strip("._")
    return n or default


def is_runtime_file(rel, patterns=RUNTIME_FILES):
    """a file the game writes into the folder while it runs (pictures, its own state), not converted data. Patterns
    without a slash match files at the top only."""
    r = rel.replace("\\", "/")
    low = r.lower()
    for p in patterns:
        p = p.lower()
        if "/" in p:
            if fnmatch.fnmatchcase(low, p) or (p.endswith("/*") and low.startswith(p[:-1])):
                return True
        elif "/" not in r and fnmatch.fnmatchcase(low, p):
            return True
    return False


class OutputFolder:
    """a folder written file by file: each write goes to <name>.tmp first, then replaces the file. written holds
    {relative path: size} of everything written in this run."""

    def __init__(self, root):
        self.root = os.path.abspath(root)
        self.written = {}

    def path(self, rel):
        p = os.path.abspath(os.path.join(self.root, rel))
        if os.path.commonpath([os.path.normcase(p), os.path.normcase(self.root)]) != os.path.normcase(self.root):
            raise ValueError(f"{rel} leaves the output folder")
        return p

    def write_bytes(self, rel, data):
        p = self.path(rel)
        os.makedirs(os.path.dirname(p), exist_ok=True)
        with open(p + ".tmp", "wb") as f:
            f.write(data)
        os.replace(p + ".tmp", p)
        self.written[rel.replace("\\", "/")] = len(data)
        return rel

    def write_json(self, rel, doc):
        return self.write_bytes(rel, json.dumps(doc, indent=1, ensure_ascii=False).encode("utf-8"))


class MeshStore:
    """mesh blobs, each once (by content), 16-byte aligned, in one file. index holds the layout records."""

    def __init__(self):
        self.index, self.by_hash, self.blobs, self.off = [], {}, [], 0

    def add(self, md, collision=False, keep_uv=True, keep_tangents=True, keep_uv1=None, keep_colors=None, extra=None):
        if collision:
            flags, blob, ranges, bnd = MS.pack(md, keep_normals=False, keep_tangents=False, keep_uv=False, keep_uv1=False,
                                               keep_colors=False)
        else:
            flags, blob, ranges, bnd = MS.pack(md, keep_tangents=keep_tangents, keep_uv=keep_uv, keep_uv1=keep_uv1,
                                               keep_colors=keep_colors)
        h = MS.digest(blob)
        if h in self.by_hash:
            return self.by_hash[h]
        mid = len(self.index)
        pad = (-self.off) % 16
        self.off += pad
        self.blobs.append((pad, blob))
        e = dict(id=mid, name=md.name, off=self.off, len=len(blob), v=md.vcount, i=sum(r[1] for r in ranges), flags=flags,
                 sub=ranges, bounds=r6(bnd), sha1=h, collision=collision)
        if extra:
            e.update(extra)
        self.index.append(e)
        self.off += len(blob)
        self.by_hash[h] = mid
        return mid

    def flush(self, out, rel="meshes.bin"):
        p = out.path(rel)
        os.makedirs(os.path.dirname(p), exist_ok=True)
        with open(p + ".tmp", "wb") as f:
            for pad, blob in self.blobs:
                f.write(b"\0" * pad)
                f.write(blob)
        os.replace(p + ".tmp", p)
        out.written[rel] = os.path.getsize(p)
        return rel


class TextureStore:
    """the textures a conversion uses, each converted and written once.

    add(obj, linear, convert) registers a Texture2D object and returns its id. convert names a conversion of
    tubekit_py.materials.convert_texture ("opaque_alpha", "alloy_spec", "std_metallic", ...), None keeps it as it is.
    add_generated(name, image, fmt, linear) registers a picture made by the converter."""

    def __init__(self):
        self.entries, self.order = {}, []

    @staticmethod
    def _key(obj):
        return (obj.assets_file.name.replace("\\", "/").split("/")[-1].lower(), obj.path_id)

    def add(self, obj, linear, convert=None):
        if obj is None or obj.type.name != "Texture2D":
            return -1
        k = (self._key(obj), linear, convert)
        if k not in self.entries:
            e = dict(id=len(self.order), obj=obj, linear=linear, convert=convert, name=obj.read().m_Name,
                     src="%s:%d" % self._key(obj))
            self.entries[k] = e
            self.order.append(e)
        return self.entries[k]["id"]

    def add_generated(self, name, image, fmt, linear):
        e = dict(id=len(self.order), obj=None, linear=linear, convert=None, name=name, src="generated", image=image, fmt=fmt)
        self.order.append(e)
        return e["id"]

    def get(self, tid):
        return self.order[tid] if 0 <= tid < len(self.order) else None

    def prune(self, used, log=None):
        """keeps the textures whose ids are in used, renumbers them; returns {old id: new id}"""
        used = sorted(set(i for i in used if i is not None and i >= 0))
        remap = {old: new for new, old in enumerate(used)}
        dropped = [e["name"] for e in self.order if e["id"] not in remap]
        self.order = [e for e in self.order if e["id"] in remap]
        for e in self.order:
            e["id"] = remap[e["id"]]
        self.entries = {k: e for k, e in self.entries.items() if e in self.order}
        if dropped and log:
            log(f"  {len(dropped)} texture(s) nothing uses are not written ({', '.join(dropped)})")
        return remap

    def file_names(self, prefix="tex/", named=False):
        """{id: relative file}: numbered (tex/000.f45t) or by name (tex/<name>.f45t, made unique)"""
        out, used = {}, set()
        for e in self.order:
            if named:
                base = safe_file_name(e["name"], "texture")
                if e["convert"] and e["convert"] != "opaque_alpha":
                    base += "_" + e["convert"].replace("+", "_")
                n, k = base, 2
                while n.lower() in used:
                    n, k = f"{base}_{k}", k + 1
                used.add(n.lower())
                out[e["id"]] = f"{prefix}{n}.f45t"
            else:
                out[e["id"]] = "%s%03d.f45t" % (prefix, e["id"])
        return out

    def write_all(self, out, prefix="tex/", named=False, log=None, trace=None):
        """converts and writes every texture; returns their records"""
        from . import materials as M
        names = self.file_names(prefix, named)
        recs = []
        for i, e in enumerate(self.order):
            fname = names[e["id"]]
            if trace:
                trace(f"texture {e['id']} {e['name']} ({e['src']}, {e['convert'] or 'as is'})")
            if e.get("obj") is None:
                data, mips = T.build_chain(e["image"], e["fmt"])
                w, h = e["image"].size
                fmt = e["fmt"]
            else:
                fmt, w, h, mips, data = M.convert_texture(e["obj"].read(), e["convert"])
            out.write_bytes(fname, T.pack_f45t(fmt, w, h, mips, data, e["linear"]))
            recs.append(dict(id=e["id"], file=fname, name=e["name"], src=e["src"], width=w, height=h,
                             format=T.NAMES.get(fmt, str(fmt)), unity_format=fmt, mips=mips, linear=e["linear"],
                             convert=e["convert"], bytes=len(data)))
            if log and ((i + 1) % 20 == 0 or i + 1 == len(self.order)):
                log(f"  textures {i + 1}/{len(self.order)}")
        return recs


def list_files(root, runtime=RUNTIME_FILES, skip=OWN_FILES, skip_dirs=("previews/",)):
    """{relative path: absolute path} of the converted files in a folder"""
    out = {}
    for d, _, names in os.walk(root):
        for n in names:
            p = os.path.join(d, n)
            rel = os.path.relpath(p, root).replace("\\", "/")
            if rel in skip or rel.endswith(".tmp") or rel.startswith(tuple(skip_dirs)) or is_runtime_file(rel, runtime):
                continue
            out[rel] = p
    return out


def write_manifest(root, fmt, producer_version, source=None, extra=None, runtime=RUNTIME_FILES, note=None):
    """manifest.json last, listing every converted file with its size and hash; returns the manifest"""
    files = {rel: {"size": os.path.getsize(p), "sha256": sha256(p)} for rel, p in sorted(list_files(root, runtime).items())}
    from . import PRODUCER
    m = {"format": fmt, "extractor": producer_version, "producer": PRODUCER, "complete": True,
         "created": time.strftime("%Y-%m-%d %H:%M:%S"), "source": source or {},
         "total_bytes": sum(f["size"] for f in files.values()), "files": files}
    if note:
        m["note"] = note
    if extra:
        m.update(extra)
    p = os.path.join(root, "manifest.json")
    with open(p + ".tmp", "w", encoding="utf-8") as f:
        json.dump(m, f, indent=1)
    os.replace(p + ".tmp", p)
    return m


def check_manifest(root, deep=True, runtime=RUNTIME_FILES, fmt=None, min_producer=None):
    """the manifest's own problems: missing, incomplete, other format, older producer, a file missing or changed"""
    problems = []
    mpath = os.path.join(root, "manifest.json")
    if not os.path.isfile(mpath):
        return ["manifest.json is missing"], None
    try:
        with open(mpath, encoding="utf-8") as f:
            man = json.load(f)
    except (OSError, ValueError) as e:
        return [f"manifest.json cannot be read ({e})"], None
    if not man.get("complete"):
        problems.append("manifest.json does not say the conversion completed")
    if fmt is not None and man.get("format") != fmt:
        problems.append(f"the folder is format {man.get('format')}, not {fmt}")
    if min_producer and compare_versions(str(man.get("extractor", "0")), min_producer) < 0:
        problems.append(f"the folder was written by version {man.get('extractor')}, older than {min_producer}")
    for name, meta in (man.get("files") or {}).items():
        if is_runtime_file(name, runtime):
            continue
        p = os.path.join(root, name)
        if not os.path.isfile(p):
            problems.append(f"{name} is missing")
            continue
        if os.path.getsize(p) != meta.get("size"):
            problems.append(f"{name} is {os.path.getsize(p)} bytes, the manifest says {meta.get('size')}")
        elif deep and meta.get("sha256") and sha256(p) != meta["sha256"]:
            problems.append(f"{name} differs from the manifest")
    return problems, man


def compare_versions(a, b):
    """-1, 0, or 1, comparing dotted versions number by number (as TubeKit's Versions.Compare)"""
    def parts(v):
        return [int(x) if x.isdigit() else 0 for x in re.split(r"[.\-+]", v.strip())]
    pa, pb = parts(a), parts(b)
    n = max(len(pa), len(pb))
    pa += [0] * (n - len(pa))
    pb += [0] * (n - len(pb))
    return (pa > pb) - (pa < pb)


def check_files(root, names):
    """problems of the converted files by their kind: texture, cubemap, WAV, PNG"""
    from .unity import audio as A
    problems = []
    for rel in names:
        p = os.path.join(root, rel)
        low = rel.lower()
        try:
            if low.endswith(".f45t"):
                with open(p, "rb") as f:
                    problems += [f"{rel}: {x}" for x in T.check_f45t(f.read())]
            elif low.endswith(".f45c"):
                with open(p, "rb") as f:
                    problems += [f"{rel}: {x}" for x in T.check_f45c(f.read())]
            elif low.endswith(".wav"):
                with open(p, "rb") as f:
                    problems += [f"{rel}: {x}" for x in A.check_wav(f.read())]
            elif low.endswith(".png"):
                with open(p, "rb") as f:
                    if f.read(8) != b"\x89PNG\r\n\x1a\n":
                        problems.append(f"{rel}: not a PNG file")
        except OSError as e:
            problems.append(f"{rel}: {e.strerror or e}")
    return problems


def check_campaigns(root):
    """the errors of <root>\\campaigns.json as TubeKit reads it: the file's own, and each campaign left out. Warnings
    and information are not problems here (tubekit.py campaigns prints them all)"""
    from . import campaignpkg as C
    path = os.path.join(root, C.FILE_NAME)
    try:
        with open(path, encoding="utf-8") as f:
            text = f.read()
    except OSError as e:
        return [f"campaigns.json cannot be read ({e.strerror or e})"]
    doc = C.read_and_check(text, lambda rel: os.path.isfile(os.path.join(root, rel)))
    if doc["error"] is not None:
        return [f"campaigns.json: {doc['error']}"]
    out = [f"campaigns.json: {t}" for sev, t in doc["messages"] if sev == C.ERROR]
    if not out and any(not c["valid"] for c in doc["campaigns"]):
        bad = ", ".join(c["id"] for c in doc["campaigns"] if not c["valid"])
        out.append(f"campaigns.json: these campaigns would be left out: {bad}. Run tubekit.py campaigns on the file for why")
    return out


def verify(root, deep=True, log=print, need_manifest=True):
    """checks a written folder on its own: the manifest, every file by its kind, and an item package's own rules.
    Returns the problems ([] when it is good). need_manifest False: an item package that has no manifest.json (one
    written by hand or by TubeKit for Unity, not by the converter) is checked without one, and so is a folder that holds
    a campaigns.json and no item package (a mod of campaigns alone), whose campaigns.json is checked as TubeKit reads
    it."""
    has_items = os.path.isfile(os.path.join(root, "items.json"))
    has_campaigns = os.path.isfile(os.path.join(root, "campaigns.json"))
    campaigns_only = has_campaigns and not has_items
    if not need_manifest and not os.path.isfile(os.path.join(root, "manifest.json")) and (has_items or has_campaigns):
        problems, man = [], None
    elif not need_manifest and not os.path.isfile(os.path.join(root, "manifest.json")):
        problems, man = ["the folder holds no items.json, campaigns.json, or manifest.json, so it is not an item "
                         "package, a campaign folder, or a converted folder"], None
    else:
        problems, man = check_manifest(root, deep)
    if campaigns_only:
        problems += check_campaigns(root)
    names = list((man or {}).get("files", {}).keys()) or list(list_files(root).keys())
    problems += check_files(root, [n for n in names if os.path.isfile(os.path.join(root, n))])
    if os.path.isfile(os.path.join(root, "items.json")):
        from . import items as I
        problems += I.check_folder(root)
    from . import origin as O
    problems += O.check(root)
    for p in problems:
        log("  FAIL " + p)
    return problems
