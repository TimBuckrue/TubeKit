"""A first-game mod, read as data: its layout, its bundles, and its items, each with the porting tier it falls in.

Layouts seen in first-game item mods (all hold the same kind of bundles):
    meatkit    a plugin DLL the mod's build tool generated, beside the bundles (listed by name, never loaded)
    stratum    a project.yaml beside a small bootstrap DLL, the bundles under resources\\
    deli       a .deli file: a zip with manifest.json naming its bundles and loaders
    thunderstore   any of these inside a package with manifest.json, icon.png, and README.md
An item mod has a data bundle (FVRObject and spawner entries) and often a "late_" bundle with the prefabs. A bundle
pair is opened together, so the data's references into the prefabs resolve, whatever the layout.

Tiers:
    prop, attachment          convert as format 1's kinds
    round, magazine, gun      convert as format 2's kinds made from a game item (tubekit_py.arms). A gun converts
                              when the game has a gun of its action that TubeKit builds on (self-loading, pump,
                              bolt, break, rolling block, revolver). Any other is listed as not converted
    none                      not an item this converter knows (melee, grenades, code, maps)
"""
import json
import os
import re

from . import safety, tables
from .unity import files as UF

PORTABLE = ("prop", "attachment")
ARMS = ("round", "magazine", "gun")
RESERVED = ()
# assemblies of the first game; a script from any other assembly is the mod's own or a script library's
GAME_ASSEMBLIES = ("Assembly-CSharp.dll", "Assembly-CSharp-firstpass.dll", "UnityEngine.dll", "UnityEngine.UI.dll")


class Bundle:
    def __init__(self, name, src, member):
        self.name, self.src, self.member = name, src, member

    def open_with(self, others=()):
        """a Source over this bundle and others (opened together)"""
        group = [self] + [o for o in others if o is not None]
        paths = [b.src.path(b.member) for b in group]
        if all(paths):
            return UF.open_paths(paths)
        return UF.open_bytes([(b.name, b.src.read(b.member)) for b in group])


class ModScan:
    """layouts, manifests (text fields only, no local paths), bundles, pairs, DLL names, and notes"""

    def __init__(self):
        self.layouts, self.manifest, self.deli, self.stratum = [], None, None, None
        self.bundles, self.pairs, self.dlls, self.notes, self.items = {}, [], [], [], []


def _json(src, name):
    try:
        return json.loads(src.read(name).decode("utf-8-sig", "replace"))
    except (ValueError, OSError):
        return None


def _stratum(text):
    """the asset lines of a Stratum project.yaml: [(path pattern, plugin, loader)] (read as text, no YAML library)"""
    out, cur = [], {}
    for line in text.splitlines():
        m = re.match(r"\s*-?\s*(path|plugin|loader)\s*:\s*(.+?)\s*$", line)
        if not m:
            continue
        cur[m.group(1)] = m.group(2).strip("'\"")
        if all(k in cur for k in ("path", "plugin", "loader")):
            out.append((cur["path"], cur["plugin"], cur["loader"]))
            cur = {}
    return out


def scan(path):
    """reads a mod folder, zip, or .deli file as data: a ModScan"""
    src = safety.open_source(path)
    ms = ModScan()
    sources = [("", src)] + safety.nested_zips(src)
    for prefix, s in sources:
        for n in s.names():
            low = n.lower()
            base = low.split("/")[-1]
            if base == "manifest.json":
                d = _json(s, n)
                if isinstance(d, dict) and "assets" in d and "guid" in d:
                    ms.deli = {k: d.get(k) for k in ("guid", "version", "name", "description", "authors", "assets")}
                    ms.layouts.append("deli")
                elif isinstance(d, dict) and "version_number" in d:
                    ms.manifest = {k: d.get(k) for k in ("name", "author", "version_number", "description", "dependencies")}
                    ms.layouts.append("thunderstore")
                elif isinstance(d, dict) and "manifestRevision" in d:
                    ms.layouts.append("sideloader")
                    ms.notes.append("It is a replacer of the first game's assets. Replacers do not convert.")
            elif base == "project.yaml":
                ms.stratum = _stratum(s.read(n).decode("utf-8", "replace"))
                ms.layouts.append("stratum")
            elif low.endswith(".dll"):
                ms.dlls.append(base)
            elif low.endswith(".deli") or low.endswith(".h3mod") or low.endswith(".hotmod"):
                continue
            try:
                head = s.head(n, 64)
            except OSError:
                continue
            if UF.kind_of_bytes(head, None) == "bundle":
                key = (prefix + "/" if prefix else "") + n
                ms.bundles[key] = Bundle(n.split("/")[-1], s, n)
    if ms.dlls and "stratum" not in ms.layouts and "deli" not in ms.layouts and ms.bundles:
        ms.layouts.append("meatkit")
    if "stratum" in ms.layouts and ms.dlls:
        ms.notes.append("Its DLLs are a loader's bootstrap. They are listed, never loaded.")
    # pairs: X with late_X (same folder), else a bundle on its own
    by_name = {}
    for k, b in ms.bundles.items():
        by_name.setdefault(os.path.dirname(k) + "|" + b.name.lower(), k)
    used = set()
    for k, b in ms.bundles.items():
        if b.name.lower().startswith("late_"):
            continue
        late = by_name.get(os.path.dirname(k) + "|late_" + b.name.lower())
        ms.pairs.append((k, late))
        used.add(k)
        if late:
            used.add(late)
    for k in ms.bundles:
        if k not in used:
            ms.pairs.append((k, None))
    if not ms.bundles:
        ms.notes.append("It holds no asset bundles: there is no content to convert.")
    return ms


def _fvrobjects(source):
    """[(level, FVRObject fields)] of every FVRObject (a data asset with ItemID and m_anvilPrefab)"""
    out = []
    for name in source.files:
        lv = source.level(name)
        for o in lv.O.values():
            if o.type.name != "MonoBehaviour":
                continue
            f = lv.fields(o)
            if f and "ItemID" in f and "m_anvilPrefab" in f:
                out.append((lv, o, f))
    return out


def _spawner_entries(source):
    """{ItemID: spawner info} from ItemSpawnerID and ItemSpawnerEntry assets"""
    out = {}
    for name in source.files:
        lv = source.level(name)
        for o in lv.O.values():
            if o.type.name != "MonoBehaviour":
                continue
            f = lv.fields(o)
            if not f:
                continue
            if "MainObjectID" in f and "EntryPath" in f:
                # OtherLoader's ItemSpawnerEntry. As OtherLoader does on load (PopulateIDsFromObj), an item named by
                # reference (MainObjectObj, SecondaryObjs, SpawnWithObjs) wins over, or adds to, the IDs typed in
                def item_id(pp):
                    fo = lv.res(pp, o.assets_file) if pp else None
                    ff = lv.fields(fo) if fo is not None else None
                    return ff.get("ItemID") if ff else None
                main = item_id(f.get("MainObjectObj")) or f.get("MainObjectID")
                sec = list(f.get("SecondaryObjectIDs") or [])
                for pp in f.get("SecondaryObjs") or []:
                    x = item_id(pp)
                    if x and x not in sec:
                        sec.append(x)
                if not main:
                    continue                  # a category of its own: a name and an icon, no item
                out[main] = dict(path=f.get("EntryPath"), page=f.get("Page"), secondaries=sec,
                                 name=f.get("DisplayName") or None,
                                 listed=bool(f.get("IsDisplayedInMainEntry", 1)))
            elif "MainObject" in f and "SubCategory" in f:
                mo = lv.res(f["MainObject"], o.assets_file)
                mf = lv.fields(mo) if mo is not None else None
                if mf and "ItemID" in mf:
                    sec = []
                    for sp in f.get("Secondaries") or []:
                        so = lv.res(sp, o.assets_file)
                        sf = lv.fields(so) if so is not None else None
                        mo2 = lv.res(sf.get("MainObject"), so.assets_file) if sf else None
                        mf2 = lv.fields(mo2) if mo2 is not None else None
                        if mf2 and mf2.get("ItemID"):
                            sec.append(mf2["ItemID"])
                    out[mf["ItemID"]] = dict(category=f.get("Category"), subcategory=f.get("SubCategory"),
                                             subcategoryName=tables.SPAWNER_SUBCATEGORIES.get(f.get("SubCategory")),
                                             name=f.get("DisplayName"), secondaries=sec)
    return out


def find_prefab(source, asset_name):
    """(level, root game object) of a container path in any file of the source, or (None, None)"""
    for name in source.files:
        lv = source.level(name)
        g = lv.prefab_by_asset(asset_name)
        if g is not None:
            return lv, g
    return None, None


def wrapper_id(lv, root):
    """the ItemID of the item definition (FVRObject) a prefab's root names as itself (ObjectWrapper), or None"""
    phys = lv.script_with(root, "ObjectWrapper")
    if phys is None:
        return None
    wo = lv.res(phys[2].get("ObjectWrapper"), phys[1].assets_file)
    wf = lv.fields(wo) if wo is not None else None
    return (wf or {}).get("ItemID") or None


def classify_prefab(lv, root):
    """(tier, detail dict) of a prefab, from its components' type trees"""
    from . import scripts as SC
    classes, foreign, shaders = [], set(), set()
    behaviors = {}
    renderers = skinned = 0
    for g in lv.walk(root):
        for c in lv.components(g):
            tn = c.type.name
            if tn == "MonoBehaviour":
                asm, ns, cls = lv.script_info(c)
                classes.append(cls)
                if asm not in GAME_ASSEMBLIES:
                    foreign.add(f"{cls} ({asm})")
                    behaviors.setdefault(f"{cls} ({asm})", SC.base_of(lv.fields(c) or {})[1])
            elif tn == "MeshRenderer":
                renderers += 1
                for m in lv.tt(c).get("m_Materials", []):
                    mo = lv.res(m)
                    if mo is not None:
                        shaders.add(lv.shader_name(mo))
            elif tn == "SkinnedMeshRenderer":
                skinned += 1
    root_scripts = [(c, lv.fields(mb)) for c, mb in lv.scripts(root)]
    tier, action, iface = "none", None, None
    for cls, f in root_scripts:
        if not f:
            continue
        if "RoundType" in f and "RoundClass" in f:
            tier = "round"
        elif "MagazineType" in f and ("m_capacity" in f or "m_numRounds" in f):
            tier = "magazine"
        elif "AudioClipSet" in f or "RecoilProfile" in f:
            tier, action = "gun", cls
        elif "AttachmentInterface" in f and "Sensor" in f and "Type" in f:
            tier = "attachment"
            ig = lv.go_of(f["AttachmentInterface"])
            if ig is not None:
                iface = next((c for c, _ in lv.scripts(ig)), None)
        elif "ObjectWrapper" in f and "SpawnLockable" in f and tier == "none":
            tier = "prop"
        if tier in ARMS:
            break
    if tier == "prop" and any(re.search(r"Melee|Grenade|Explosive|Knife|Sword", c or "") for c, _ in root_scripts):
        tier = "none"
    return tier, dict(classes=sorted(set(classes)), foreign=sorted(foreign), shaders=sorted(shaders), renderers=renderers,
                      skinned=skinned, action=action, interface=iface,
                      foreignBases={k: behaviors[k] for k in sorted(behaviors)})


TIER_TEXT = {
    "prop": "converts now (prop)",
    "attachment": "converts now (attachment)",
    "round": "converts now (round, made from a game round)",
    "magazine": "converts now (magazine, made from a game magazine)",
    "gun": "converts now (gun, made from a game gun)",
    "gun-no": "does not convert: the game has no gun of its action that TubeKit builds on",
    "none": "does not convert",
}


def tier_text(tier, action=None):
    """what a tier means for a person; a gun's text says whether its class converts"""
    if tier == "gun" and action not in tables.FIRST_GUN_CLASSES:
        return TIER_TEXT["gun-no"] + f" ({tables.ACTIONS_NOT_CONVERTED.get(action, 'its action')}, {action})"
    return TIER_TEXT[tier]


def list_items(ms, log=None):
    """fills ms.items: one dict per FVRObject of every bundle pair"""
    ms.items = []
    for data_key, late_key in ms.pairs:
        b = ms.bundles[data_key]
        late = ms.bundles.get(late_key) if late_key else None
        try:
            source = b.open_with([late])
        except Exception as e:
            ms.notes.append(f"The bundle {b.name} could not be read ({e.__class__.__name__}: {e}).")
            continue
        unity = source.unity_version
        if unity and not unity.startswith("5."):
            ms.notes.append(f"The bundle {b.name} was built with Unity {unity}, not the first game's 5.6.")
        spawner = _spawner_entries(source)
        for lv, o, f in _fvrobjects(source):
            asset = (f.get("m_anvilPrefab") or {}).get("AssetName") or ""
            plv, root = find_prefab(source, asset) if asset else (None, None)
            sp = spawner.get(f.get("ItemID")) or {}
            item = dict(id=f.get("ItemID"), name=sp.get("name") or f.get("DisplayName") or f.get("ItemID"), bundle=b.name,
                        prefabBundle=late.name if late else b.name, asset=asset,
                        category=tables.OBJECT_CATEGORIES.get(f.get("Category"), f.get("Category")),
                        categoryNumber=f.get("Category"), spawner=spawner.get(f.get("ItemID")), tier="none")
            if root is None:
                item["note"] = "its prefab is not in the mod's bundles"
            else:
                tier, d = classify_prefab(plv, root)
                item.update(tier=tier, prefab=plv.gos[root]["m_Name"], **d)
                other = wrapper_id(plv, root)
                if other and other != f.get("ItemID"):
                    item["note"] = (f"its prefab names the item {other} as itself (ObjectWrapper). It is converted as "
                                    f"{f.get('ItemID')}, the item its spawner entry lists")
            item["tierText"] = tier_text(item["tier"], item.get("action"))
            ms.items.append(item)
        if not _fvrobjects(source):
            lv = source.level()
            for name, g in lv.prefabs().items():
                tier, d = classify_prefab(lv, g)
                if tier != "none":
                    ms.items.append(dict(id=name, name=name, bundle=b.name, prefabBundle=b.name, asset=None, prefab=name,
                                         tier=tier, tierText=tier_text(tier, d.get("action")), **d))
    return ms.items


def summary(ms):
    """text lines for a person"""
    out = ["Layout: " + (", ".join(dict.fromkeys(ms.layouts)) or "unknown")]
    if ms.manifest:
        out.append(f"Package: {ms.manifest.get('name')} {ms.manifest.get('version_number')}"
                   + (f" by {ms.manifest.get('author')}" if ms.manifest.get("author") else ""))
        deps = ms.manifest.get("dependencies") or []
        if deps:
            out.append("Depends on: " + ", ".join(deps))
    if ms.deli:
        out.append(f"Deli mod: {ms.deli.get('name')} {ms.deli.get('version')}")
    if ms.stratum:
        out.append("Loader entries: " + ", ".join(f"{p} ({l})" for p, _, l in ms.stratum))
    if ms.dlls:
        out.append("DLLs (listed only, never loaded): " + ", ".join(sorted(set(ms.dlls))))
    for d, l in ms.pairs:
        b = ms.bundles[d]
        out.append(f"Bundle: {b.name}" + (f" with its prefabs in {ms.bundles[l].name}" if l else ""))
    for it in ms.items:
        out.append(f"Item {it['id']} \"{it['name']}\": {it['tierText']}")
        if it.get("prefab"):
            out.append(f"    prefab {it['prefab']}, category {it.get('category')}, {it.get('renderers', 0)} renderers")
        if it.get("interface"):
            out.append(f"    attachment interface {it['interface']}: its behavior is not converted, only its body")
        if it.get("action"):
            out.append(f"    gun class {it['action']}")
        if it.get("foreign"):
            fb = it.get("foreignBases") or {}
            out.append("    scripts of the mod's own or of a script library, whose behavior is not converted: "
                       + "; ".join(f"{x}, {fb[x]}" if x in fb else x for x in it["foreign"]))
        if it.get("shaders"):
            out.append("    shaders: " + ", ".join(it["shaders"]))
        if it.get("skinned"):
            out.append(f"    {it['skinned']} skinned meshes: not in format 1")
        if it.get("note"):
            out.append("    " + it["note"])
    out += ms.notes
    counts = {}
    for it in ms.items:
        counts[it["tier"]] = counts.get(it["tier"], 0) + 1
    if ms.items:
        out.append("Tiers: " + ", ".join(f"{v} {k}" for k, v in sorted(counts.items())))
    return out
