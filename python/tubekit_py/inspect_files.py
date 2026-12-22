"""inspect: what a Unity file, a set of files, or a first-game mod holds, for a person deciding what to convert.

    a mod (folder, zip, .deli)   its layout, bundles, and each item with its porting tier
    a Unity file                 objects by type, prefabs, scripts with their field names
    --prefab NAME                that prefab's hierarchy with each object's components
    --object PATH_ID             one object's fields, as JSON
"""
import json
import os

from . import modscan
from .unity import files as UF


def _fields_preview(f, limit=40):
    keys = [k for k in f.keys() if k not in ("m_GameObject", "m_Enabled", "m_Script", "m_Name")]
    more = len(keys) - limit
    return ", ".join(keys[:limit]) + (f", and {more} more" if more > 0 else "")


def inspect_unity(paths, prefab=None, object_id=None):
    """(lines, data) for Unity files opened together"""
    src = UF.open_paths(paths)
    lines, data = [], {"files": src.info, "serialized": []}
    for i in src.info:
        lines.append(f"{i['file']}: {i['kind']}, Unity {i['unity'] or 'unknown'}, {i['bytes']:,} bytes")
    for name in src.files:
        lv = src.level(name)
        counts = {}
        for o in lv.O.values():
            counts[o.type.name] = counts.get(o.type.name, 0) + 1
        entry = {"name": name, "types": counts, "prefabs": sorted(lv.prefabs()), "scripts": {}}
        lines.append(f"  {name}: " + ", ".join(f"{v} {k}" for k, v in sorted(counts.items(), key=lambda x: -x[1])))
        seen = {}
        for o in lv.O.values():
            if o.type.name != "MonoBehaviour":
                continue
            asm, ns, cls = lv.script_info(o)
            full = (ns + "." if ns else "") + cls
            if full in seen:
                seen[full]["count"] += 1
                continue
            f = lv.fields(o)
            seen[full] = {"assembly": asm, "count": 1, "fields": list(f.keys()) if f is not None else None}
        entry["scripts"] = seen
        if lv.container():
            lines.append(f"    prefabs ({len(entry['prefabs'])}): " + ", ".join(entry["prefabs"][:60])
                         + (", ..." if len(entry["prefabs"]) > 60 else ""))
        for full, s in sorted(seen.items()):
            fl = "no type tree (read its fields with tubekit_py.unity.rawscript)" if s["fields"] is None else \
                _fields_preview(dict.fromkeys(s["fields"]))
            lines.append(f"    script {full} ({s['assembly']}) x{s['count']}: {fl}")
        if prefab:
            g = lv.prefabs().get(prefab)
            if g is not None:
                lines.append(f"  prefab {prefab}:")
                lines += _hierarchy(lv, g)
        if object_id is not None and int(object_id) in lv.O:
            o = lv.O[int(object_id)]
            f = lv.fields(o)
            lines.append(json.dumps(f, indent=1, default=str) if f is not None else f"object {object_id} has no type tree")
        data["serialized"].append(entry)
    return lines, data


def _hierarchy(lv, root):
    out = []

    def walk(g, depth):
        go = lv.gos[g]
        comps = []
        for c in lv.components(g):
            if c.type.name in ("Transform", "RectTransform"):
                continue
            if c.type.name == "MonoBehaviour":
                comps.append(lv.script_class(c))
            else:
                comps.append(c.type.name)
        off = "" if go.get("m_IsActive", 1) else " (off)"
        out.append("    " + "  " * depth + go["m_Name"] + off + (": " + ", ".join(comps) if comps else ""))
        for ch in lv.children(g):
            walk(ch, depth + 1)
    walk(root, 0)
    return out


def inspect_mod(path):
    ms = modscan.scan(path)
    modscan.list_items(ms)
    data = {"layouts": list(dict.fromkeys(ms.layouts)), "manifest": ms.manifest, "deli": ms.deli,
            "bundles": [b.name for b in ms.bundles.values()], "dlls": sorted(set(ms.dlls)), "items": ms.items,
            "notes": ms.notes}
    return modscan.summary(ms), data


def inspect(paths, prefab=None, object_id=None):
    """(lines, data) for what the paths are"""
    if len(paths) == 1 and (os.path.isdir(paths[0]) or (os.path.isfile(paths[0]) and UF.kind_of(paths[0]) is None)):
        return inspect_mod(paths[0])
    return inspect_unity(paths, prefab, object_id)
