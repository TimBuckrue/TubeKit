"""A first-game mod's scripts that do not convert, described from what their fields say.

A component whose class is not one of the first game's (a mod's own script, compiled by MeatKit into the mod's DLL, or
a script library's) cannot run in H3VR2, and its DLL is never loaded. Its type tree still names every serialized field
and what each points at, so the converter can tell the mod maker which class it was, on which node, what kind of first-
game object it extended, what it referenced (sounds, sound sources, prefabs it spawns, nodes, colliders), and what they
can do next. Nothing here reads or runs code: only the bundle's own field data.

The fields of a subclass follow its base class's fields in a type tree. The base is recognized by fields every subclass
of it carries, and the class's own fields are the ones after the base's last field."""
from . import modscan

# (kind, words for a person, fields that mark it, the base's last serialized field)
BASES = (
    ("attachment", "a first-game attachment (FVRFireArmAttachment)", ("AttachmentInterface", "Sensor", "ObjectWrapper"), None),
    ("physical", "a first-game physical object (FVRPhysicalObject)", ("ObjectWrapper", "SpawnLockable", "Harnessable"),
     "m_containedObjects"),
    ("interactive", "a first-game interactive part (FVRInteractiveObject)", ("ControlType", "IsSimpleInteract", "PoseOverride"),
     "m_colliders"),
)
PLAIN = ("plain", "a plain Unity component (MonoBehaviour)")
UNITY_FIELDS = ("m_GameObject", "m_Enabled", "m_Script", "m_Name", "m_ObjectHideFlags", "m_PrefabParentObject",
                "m_PrefabInternal", "m_CorrespondingSourceObject", "m_PrefabInstance", "m_PrefabAsset", "m_EditorHideFlags",
                "m_EditorClassIdentifier")
COLLIDERS = ("BoxCollider", "SphereCollider", "CapsuleCollider", "MeshCollider")
MAX_LISTED = 4
# script libraries item mods depend on, by the start of their assembly name
LIBRARIES = ("OpenScripts", "H3VRUtilities", "PuppyScripts", "ModularWorkshop", "Sodalite", "OtherLoader")


def is_foreign(assembly):
    """a class from outside the first game: the mod's own, or a script library's"""
    return assembly not in modscan.GAME_ASSEMBLIES


def base_of(fields):
    """(kind, words) of the first-game class a script extends, from its fields"""
    for kind, words, marks, _ in BASES:
        if fields and all(m in fields for m in marks):
            return kind, words
    return PLAIN


def own_fields(fields):
    """[(name, value)] of the fields the class adds to its base, in their order"""
    if not fields:
        return []
    names = list(fields)
    kind = base_of(fields)[0]
    last = next((b[3] for b in BASES if b[0] == kind), None)
    if last and last in fields:
        names = names[names.index(last) + 1:]
    elif kind != "plain":
        return []                       # the base's end is not known: listing its fields would mislead
    return [(n, fields[n]) for n in names if n not in UNITY_FIELDS]


def _is_pptr(v):
    return isinstance(v, dict) and set(v) == {"m_FileID", "m_PathID"}


class Describer:
    """describes the objects a script's fields point at, inside one prefab (root) of a level"""

    def __init__(self, lv, root, prefab_names=None):
        self.lv, self.root = lv, root
        self.prefab_roots = {}
        try:
            for name, g in (prefab_names if prefab_names is not None else lv.prefabs()).items():
                self.prefab_roots[g] = name
        except Exception:  # noqa: BLE001  (a test double without a container)
            pass
        self.inside = set(lv.walk(root))

    def node(self, g):
        p = self.lv.node_path(g, self.root) if g in self.inside else None
        return (p or self.lv.gos[g]["m_Name"]) if p is not None else None

    def sound(self, o):
        try:
            t = self.lv.tt(o)
        except Exception:  # noqa: BLE001
            return "a sound"
        n, s = t.get("m_Name") or "?", float(t.get("m_Length") or 0)
        return f"the sound {n} ({s:.1f} s)" if s else f"the sound {n}"

    def prefab(self, g):
        """a prefab of the bundle outside this item: its name and the classes on its objects"""
        name = self.prefab_roots.get(g, self.lv.gos[g]["m_Name"])
        classes = []
        for x in self.lv.walk(g):
            for c in self.lv.components(x):
                tn = c.type.name
                if tn == "MonoBehaviour":
                    cls = self.lv.script_info(c)[2]
                elif tn in ("ParticleSystem", "Light", "AudioSource"):
                    cls = {"ParticleSystem": "particles", "Light": "a light", "AudioSource": "a sound source"}[tn]
                else:
                    continue
                if cls not in classes:
                    classes.append(cls)
        return f"the prefab {name}" + (f" ({', '.join(classes[:6])})" if classes else "")

    def one(self, pp, sf):
        """words for the object a PPtr names, or None for an empty reference"""
        if not pp or not pp.get("m_PathID"):
            return None
        lv = self.lv
        o = lv.res(pp, sf)
        if o is None:
            return "an object in a file that is not open"
        tn = o.type.name
        if tn == "AudioClip":
            return self.sound(o)
        if tn in ("GameObject", "Transform", "RectTransform"):
            g = o.path_id if tn == "GameObject" else lv.go_of_tr(o.path_id) if o.path_id in lv.trs else None
            if g is None or g not in lv.gos:
                return f"a {tn}"
            if g in self.inside:
                return f"node {self.node(g)}"
            if g in self.prefab_roots or lv.parent_tr(lv.go2tr[g]) is None:
                return self.prefab(g)
            return f"the object {lv.gos[g]['m_Name']} of another prefab"
        try:
            g = lv.go_of(pp, sf)
        except Exception:  # noqa: BLE001
            g = None
        where = f" on node {self.node(g)}" if g is not None and g in self.inside else ""
        if tn == "MonoBehaviour":
            asm, _, cls = lv.script_info(o)
            if g is None:
                n = _mb_name(lv, o)
                return f"the data asset {cls}" + (f" {n}" if n else "")
            return f"the component {cls}{where}"
        if tn == "AudioSource":
            return f"the sound source{where}"
        if tn in COLLIDERS:
            return f"the {tn[:-8].lower()} collider{where}"
        try:
            n = lv.tt(o).get("m_Name")
        except Exception:  # noqa: BLE001
            n = None
        return f"the {tn} {n}" if n else f"a {tn}{where}"

    def value(self, v, sf):
        """words for a field's value, or None when it holds nothing worth saying"""
        if _is_pptr(v):
            return self.one(v, sf)
        if isinstance(v, list):
            if not v:
                return None
            if all(_is_pptr(x) for x in v):
                words = [w for w in (self.one(x, sf) for x in v) if w]
                if not words:
                    return None
                uniq = list(dict.fromkeys(words))
                more = len(uniq) - MAX_LISTED
                return ", ".join(uniq[:MAX_LISTED]) + (f", and {more} more" if more > 0 else "")
            return f"a list of {len(v)}"
        if isinstance(v, bool):
            return "on" if v else "off"
        if isinstance(v, (int, float)):
            return f"{v:g}" if isinstance(v, float) else str(v)
        if isinstance(v, str):
            return f'"{v}"' if v else None
        if isinstance(v, dict) and set(v) <= set("xyzw") and v:
            return "(" + ", ".join(f"{float(v[k]):g}" for k in "xyzw" if k in v) + ")"
        return None


def _scalar(words):
    """a number, a switch, or a vector: a setting rather than a reference"""
    return words in ("on", "off") or words.startswith("(") or words.replace(".", "", 1).replace("-", "", 1).replace(
        "e", "", 1).isdigit()


def _mb_name(lv, o):
    """a data asset's own name, or None"""
    try:
        return (lv.tt(o) or {}).get("m_Name") or None
    except Exception:  # noqa: BLE001
        return None


def describe(lv, root, mb, describer=None):
    """{class, assembly, namespace, base, baseWords, fields: [(name, words)], refs: {kind: count}} of one script"""
    asm, ns, cls = lv.script_info(mb)
    f = lv.fields(mb) or {}
    kind, words = base_of(f)
    d = describer or Describer(lv, root)
    out, refs = [], {"sound": 0, "prefab": 0, "node": 0, "source": 0, "collider": 0, "component": 0}
    for name, v in own_fields(f):
        w = d.value(v, mb.assets_file)
        if w is None:
            continue
        for k, mark in (("sound", "the sound "), ("prefab", "the prefab "), ("node", "node "), ("source", "the sound source"),
                        ("collider", " collider"), ("component", "the component ")):
            refs[k] += w.count(mark)
        out.append((name, w))
    return {"class": cls, "assembly": asm, "namespace": ns, "base": kind, "baseWords": words, "fields": out,
            "refs": {k: v for k, v in refs.items() if v}}


def what_it_did(desc):
    """a short guess at the behavior, from what the fields reference (never from code)"""
    r = desc["refs"]
    parts = []
    if r.get("sound") or r.get("source"):
        parts.append("plays sounds")
    if r.get("prefab"):
        parts.append("spawns prefabs")
    if r.get("collider"):
        parts.append("switches colliders")
    if desc["base"] == "interactive":
        parts.append("reacts to the hand")
    if not parts:
        return None
    if len(parts) > 1:
        parts[-1] = "and " + parts[-1]
    return "by its fields, it " + (", " if len(parts) > 2 else " ").join(parts)


def is_library(assembly):
    """a known script library of the first game's mod scene (by its assembly's name)"""
    low = (assembly or "").lower()
    return low.endswith(".mm.dll") or any(low.startswith(x.lower()) for x in LIBRARIES)


def next_step(desc, own_dll):
    """what the mod maker can do, for a script of this kind"""
    if own_dll:
        where = f"Its code is in {desc['assembly']}, which ships with the mod and is listed, never loaded"
    elif is_library(desc["assembly"]):
        where = f"It is from the script library {desc['assembly']}, which TubeKit does not carry"
    else:
        where = f"Its code is in {desc['assembly']}, which is never loaded"
    if desc["base"] in ("physical", "attachment"):
        keep = "The item converts as a prop with its look, colliders, and mass"
    elif desc["base"] == "interactive":
        keep = "Its node converts as a still part of the item"
    else:
        keep = "Its node converts without it"
    return (f"{keep}. {where}. To bring the behavior back, write it again for H3VR2 in a TubeKit plugin "
            f"(docs\\PORTING_H3VR.md, Porting code), with the sounds and prefabs it names")


def notes_for(lv, root, node_of, dlls=()):
    """hand-work lines for every script from outside the first game on a prefab's converted nodes, one per class,
    and [description dicts] for the report"""
    d = Describer(lv, root)
    by_class, order = {}, []
    for g in lv.walk(root):
        if g not in node_of:
            continue
        for c, mb in lv.scripts(g):
            asm = lv.script_info(mb)[0]
            if not is_foreign(asm):
                continue
            desc = describe(lv, root, mb, d)
            key = (desc["class"], asm)
            if key not in by_class:
                by_class[key] = dict(desc, nodes=[])
                order.append(key)
            by_class[key]["nodes"].append(node_of[g])
    lines, recs = [], []
    own = {x.lower() for x in dlls}
    for key in order:
        desc = by_class[key]
        nodes = desc["nodes"]
        if len(nodes) == 1:
            where = f"node {nodes[0]}"
        elif len(nodes) == 2:
            where = f"nodes {nodes[0]} and {nodes[1]}"
        else:
            where = "nodes " + ", ".join(nodes[:-1]) + f", and {nodes[-1]}"
        text = (f"{where}: the component {desc['class']} ({desc['assembly']}) is not converted. It is "
                f"{desc['baseWords']} with its own behavior")
        guess = what_it_did(desc)
        if guess:
            text += f": {guess}"
        # what the fields point at says most, then settings that are not 0. The report keeps every field
        refs = [(n, w) for n, w in desc["fields"] if not _scalar(w)]
        nums = [(n, w) for n, w in desc["fields"] if _scalar(w) and w not in ("0", "off")]
        shown = (refs + nums)[:8]
        if shown:
            text += ". Its fields: " + "; ".join(f"{n} = {w}" for n, w in shown)
            rest = len(refs) + len(nums) - len(shown)
            if rest > 0:
                text += f"; and {rest} more in report.json"
        step = next_step(desc, desc["assembly"].lower() in own)
        if len(nodes) > 1:
            step = step.replace("Its node converts", "Its nodes convert", 1)
        text += ". " + step
        lines.append(text)
        recs.append({"class": desc["class"], "assembly": desc["assembly"], "base": desc["base"], "nodes": nodes,
                     "fields": [{"name": n, "value": w} for n, w in desc["fields"]], "refs": desc["refs"]})
    return lines, recs


def scene_notes(lv, root, node_of):
    """hand-work lines for Unity parts of a prefab that format 1 has no place for: sound sources with a sound, and
    screen-space or world text (UI canvases)"""
    lines = []
    for g in lv.walk(root):
        if g not in node_of:
            continue
        a = lv.component(g, "AudioSource")
        if a is not None:
            t = lv.tt(a)
            clip = lv.res(t.get("m_audioClip"), a.assets_file) if t.get("m_audioClip") else None
            if clip is not None:
                try:
                    cn = lv.tt(clip).get("m_Name")
                except Exception:  # noqa: BLE001
                    cn = "?"
                lines.append(f"node {node_of[g]}: its sound source with the sound {cn}"
                             + (" (it played on spawn)" if t.get("m_PlayOnAwake") else "")
                             + " is not converted. An item plays only its attach, detach, and impact sounds")
            else:
                lines.append(f"node {node_of[g]}: its sound source is empty in the prefab. A script fills and plays it, "
                             "and neither is converted")
        if lv.component(g, "Canvas") is not None:
            lines.append(f"node {node_of[g]}: its UI canvas (text or pictures drawn by Unity's UI) is not converted")
    return lines
