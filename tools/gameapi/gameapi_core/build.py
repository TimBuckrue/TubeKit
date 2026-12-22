"""Finds the install's files, picks the assemblies, and builds the index."""

import datetime
import hashlib
import json
import os
import shutil
import struct
import time

from . import TOOL_VERSION
from .metadata import Assembly, MetadataError, TYPEDEF
from .model import Resolver, Builder
from .output import write_index, NOTICE
from . import original as ORIG

MANAGED_REL = os.path.join("recompdata", "game", "RETUBED_Data", "Managed")
DEFAULT_ROOTS = ("Footlong",)
FRAMEWORK_PREFIXES = ("System", "mscorlib", "netstandard", "Mono.", "Microsoft.")
UNITY_PREFIXES = ("UnityEngine", "Unity.")
RETUBED_PREFIXES = ("PortTest",)
OUR_FILES = ("api.jsonl", "index.md", "llm.md", "manifest.json")
OUR_DIRS = ("ns", "lists")


class BuildError(Exception):
    pass


def managed_dir(retubed):
    return os.path.join(retubed, MANAGED_REL)


def read_json(path):
    try:
        with open(path, encoding="utf-8-sig") as f:
            return json.load(f)
    except (OSError, ValueError):
        return None


def read_versions(retubed):
    info = {"retubed_version": "unknown", "game_build": "unknown", "game_source_sha256": None,
            "game_converted": None}
    if not retubed:
        return info
    rel = read_json(os.path.join(retubed, "app", "release.json")) or {}
    info["retubed_version"] = str(rel.get("version") or "unknown")
    info["game_build"] = str(rel.get("game_build") or "unknown")
    stamp = read_json(os.path.join(retubed, "recompdata", "game", "rl_build_stamp.json")) or {}
    apk = (stamp.get("inputs") or {}).get("apk") or {}
    if apk.get("sha256"):
        info["game_source_sha256"] = str(apk["sha256"]).lower()
    if stamp.get("finished"):
        info["game_converted"] = str(stamp["finished"])
    if stamp.get("release"):
        info["converted_by_retubed"] = str(stamp["release"])
    return info


def _norm(name):
    name = os.path.basename(name)
    return name[:-4] if name.lower().endswith(".dll") else name


def category(stem):
    if stem.startswith(FRAMEWORK_PREFIXES):
        return ".NET"
    if stem.startswith(UNITY_PREFIXES):
        return "Unity"
    if stem.startswith(RETUBED_PREFIXES):
        return "RETUBED"
    return "third-party"


def classify(mdir, roots=DEFAULT_ROOTS):
    """Returns a list of dicts: name, path, category, game (bool), reason."""
    out = []
    if not os.path.isdir(mdir):
        raise BuildError("No Managed folder at %s" % mdir)
    for f in sorted(os.listdir(mdir), key=str.lower):
        if not f.lower().endswith(".dll"):
            continue
        stem = f[:-4]
        path = os.path.join(mdir, f)
        cat = category(stem)
        game, reason = False, ""
        if stem == "Assembly-CSharp" or stem.startswith("Assembly-CSharp-"):
            game, reason = True, "Unity's game script assembly"
        elif any(stem.startswith(r) for r in roots):
            game, reason = True, "name starts with " + next(r for r in roots if stem.startswith(r))
        elif cat == "third-party":
            ns_hit = _namespace_probe(path, roots)
            if ns_hit:
                game, reason = True, "has types in namespace " + ns_hit
        if game:
            cat = "game"
        out.append({"name": stem, "path": path, "category": cat, "game": game, "reason": reason})
    return out


def _namespace_probe(path, roots):
    try:
        a = Assembly(path)
    except (MetadataError, OSError, struct.error, IndexError, ValueError):
        return None
    # Most of the assembly's top-level types must be in a game namespace. A few shims in a
    # game namespace inside a third-party assembly do not count.
    hits, total, first = 0, 0, None
    for row in a.tables[TYPEDEF]:
        ns = a.string(row[2])
        name = a.string(row[1])
        if not ns or name.startswith("<"):
            continue
        total += 1
        if any(ns.split(".")[0].startswith(r) for r in roots):
            hits += 1
            first = first or ns
    if total and hits * 2 > total:
        return first
    return None


def choose(entries, add=(), remove=(), all_=False):
    add = {_norm(x).lower() for x in add}
    remove = {_norm(x).lower() for x in remove}
    known = {e["name"].lower() for e in entries}
    missing = sorted((add | remove) - known)
    if missing:
        raise BuildError("Not in the Managed folder: " + ", ".join(missing))
    chosen = []
    for e in entries:
        n = e["name"].lower()
        if n in remove:
            continue
        if all_ or e["game"] or n in add:
            chosen.append(e)
    return chosen


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def is_inside(child, parent):
    try:
        c = os.path.normcase(os.path.realpath(child))
        p = os.path.normcase(os.path.realpath(parent))
        return os.path.commonpath([c, p]) == p
    except ValueError:
        return False


def prepare_out(out_dir, protected):
    for p in protected:
        if p and is_inside(out_dir, p):
            raise BuildError("The output folder is inside %s. Choose a folder outside the game." % p)
    if os.path.isdir(out_dir) and os.listdir(out_dir):
        man = read_json(os.path.join(out_dir, "manifest.json"))
        if not man or man.get("tool") != "gameapi":
            raise BuildError("%s is not empty and is not a gameapi index. Choose an empty folder." % out_dir)
        for f in OUR_FILES:
            p = os.path.join(out_dir, f)
            if os.path.isfile(p):
                os.remove(p)
        for d in OUR_DIRS:
            p = os.path.join(out_dir, d)
            if os.path.isdir(p):
                shutil.rmtree(p)
    os.makedirs(out_dir, exist_ok=True)


def folder_size(path):
    total = 0
    files = 0
    for base, _dirs, names in os.walk(path):
        for n in names:
            total += os.path.getsize(os.path.join(base, n))
            files += 1
    return total, files


def load_original(retubed, path=None, enabled=True):
    """(OriginalGame or None, words for where RETUBED labels come from, problem or None)."""
    rules = "RETUBED's naming rules"
    if not enabled:
        return None, rules, None
    path = path or ORIG.find_original(retubed)
    if not path:
        return None, rules, "the original game's metadata was not found" if retubed else None
    try:
        o = ORIG.OriginalGame.from_file(path)
    except (ORIG.OriginalError, OSError, ValueError, struct.error, IndexError) as ex:
        return None, rules, "the original game's metadata could not be read: %s" % ex
    return o, "the original game's own metadata (%s, IL2CPP metadata %s)" % (o.source, o.version), None


def build(mdir, out_dir, chosen, retubed=None, include_generated=False, extra_dirs=(), original=None,
          original_path=None, use_original=True):
    t0 = time.time()
    info = read_versions(retubed)
    prepare_out(out_dir, [retubed, mdir])
    problem = None
    if original is not None:
        source = "the original game's own metadata (%s)" % original.source
    else:
        original, source, problem = load_original(retubed, original_path, use_original)
    info["retubed_source"] = source
    resolver = Resolver([mdir] + list(extra_dirs))
    builder = Builder(resolver, include_generated=include_generated, original=original)
    types = []
    asms = []
    for e in chosen:
        before_t, before_m = builder.stats["types"], builder.stats["members"]
        try:
            a = Assembly(e["path"])
        except (MetadataError, struct.error, IndexError, ValueError) as ex:
            raise BuildError("Could not read %s: %s" % (e["path"], ex))
        types += builder.build_assembly(a, e["name"])
        asms.append({"name": a.name, "file": os.path.basename(e["path"]), "version": a.version, "mvid": a.mvid,
                     "size": os.path.getsize(e["path"]), "sha256": sha256(e["path"]),
                     "category": e["category"],
                     "types": builder.stats["types"] - before_t, "members": builder.stats["members"] - before_m})
    t_read = time.time() - t0
    info.update({
        "built": datetime.datetime.now().strftime("%Y-%m-%d %H:%M"),
        "tool_version": TOOL_VERSION,
        "managed_label": "the game's Managed folder" if retubed else "the folder given",
        "assemblies": asms,
    })
    stats = write_index(out_dir, types, info, builder.stats)
    t_total = time.time() - t0
    size, nfiles = folder_size(out_dir)
    manifest = {
        "tool": "gameapi", "tool_version": TOOL_VERSION, "notice": NOTICE,
        "built": info["built"], "retubed_version": info["retubed_version"], "game_build": info["game_build"],
        "game_source_sha256": info.get("game_source_sha256"), "game_converted": info.get("game_converted"),
        "include_generated": include_generated, "assemblies": asms,
        "retubed_labels": dict(stats["retubed"], source=source, problem=problem),
        "counts": {"types": stats["types"], "members": stats["members"],
                   "generated_types_folded": stats["generated_types_folded"],
                   "generated_members_folded": stats["generated_members_folded"],
                   "patch_notes": stats["patch_notes"]},
        "seconds": {"read": round(t_read, 2), "total": round(t_total, 2)},
        "output_bytes": size, "output_files": nfiles + 1,
    }
    with open(os.path.join(out_dir, "manifest.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(manifest, f, indent=1)
    return manifest
