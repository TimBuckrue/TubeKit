"""The scene and prefab reader: hierarchy, world matrices, active state, components, references between files,
script classes, and fields. Fields come from the file's type trees where it has them (a first-game mod's bundles do).
The first game's own files have none for scripts: there, script fields are read from raw bytes in the class's field
order (tubekit_py.unity.rawscript).

A Level works on any opened Unity file (tubekit_py.unity.files) and on test doubles with the same few members: a
file has .name, .objects {path id: object}, and .externals (each with .path), and an object has .type.name,
.path_id, .assets_file, read_typetree(), read(), and get_raw_data()."""
import struct

from . import math as umath

BASE_FIELDS = ("m_GameObject", "m_Enabled", "m_Script", "m_Name")


def _base(name):
    return name.replace("\\", "/").split("/")[-1].lower()


class Level:
    def __init__(self, files, name=None):
        self.files = {_base(k): v for k, v in files.items()}
        self.name = _base(name) if name else next(iter(self.files))
        self.sf = self.files[self.name]
        self.O = self.sf.objects
        self.gos, self.trs = {}, {}
        for pid, o in self.O.items():
            n = o.type.name
            if n == "GameObject":
                self.gos[pid] = o.read_typetree()
            elif n in ("Transform", "RectTransform"):
                self.trs[pid] = o.read_typetree()
        self.go2tr = {t["m_GameObject"]["m_PathID"]: pid for pid, t in self.trs.items()}
        self._world, self._path, self._script, self._tt, self._shader = {}, {}, {}, {}, {}

    # ------------------------------------------------------------------ references
    def file_of(self, sf, fid):
        """the file a PPtr's file id names, seen from file sf, or None when that file is not open"""
        if fid == 0:
            return sf
        if fid - 1 >= len(sf.externals) or fid < 0:
            return None
        return self.files.get(_base(sf.externals[fid - 1].path))

    def ext_name(self, sf, fid):
        if fid == 0:
            return _base(sf.name)
        return _base(sf.externals[fid - 1].path)

    def res(self, pptr, sf=None):
        """the object a PPtr dict ({m_FileID, m_PathID}) names, or None (null, or its file is not open)"""
        if not pptr:
            return None
        sf = sf or self.sf
        fid, pid = pptr["m_FileID"], pptr["m_PathID"]
        if pid == 0:
            return None
        f = self.file_of(sf, fid)
        return f.objects.get(pid) if f is not None else None

    def key(self, obj):
        return (_base(obj.assets_file.name), obj.path_id)

    def tt(self, obj):
        """the object's fields from its type tree (cached)"""
        k = self.key(obj)
        if k not in self._tt:
            self._tt[k] = obj.read_typetree()
        return self._tt[k]

    @staticmethod
    def has_type_tree(obj):
        st = getattr(obj, "serialized_type", None)
        return bool(st is not None and getattr(st, "node", None))

    def fields(self, obj):
        """a component's fields by type tree, or None when the file keeps no type tree for it (the first game's
        own scripts): read those with rawscript"""
        if obj.type.name == "MonoBehaviour" and not self.has_type_tree(obj):
            return None
        try:
            return self.tt(obj)
        except Exception:
            return None

    def shader_name(self, mat_obj):
        """the shader name of a material (cached: reading a shader parses its whole compiled program)"""
        mt = self.tt(mat_obj)
        sp = mt["m_Shader"]
        f = self.file_of(mat_obj.assets_file, sp["m_FileID"])
        k = (_base(f.name) if f is not None else "?", sp["m_PathID"])
        if k in self._shader:
            return self._shader[k]
        name = "?"
        sh = f.objects.get(sp["m_PathID"]) if f is not None else None
        if sh is not None:
            try:
                s = sh.read()
                pf = getattr(s, "m_ParsedForm", None)
                name = pf.m_Name if pf is not None else getattr(s, "m_Name", "?")
            except Exception:
                try:
                    name = sh.read_typetree().get("m_ParsedForm", {}).get("m_Name", "?")
                except Exception:
                    pass
        self._shader[k] = name
        return name

    # ------------------------------------------------------------------ hierarchy
    def go_of_tr(self, tpid):
        return self.trs[tpid]["m_GameObject"]["m_PathID"]

    def parent_tr(self, tpid):
        f = self.trs[tpid]["m_Father"]["m_PathID"]
        return f if f else None

    def local(self, tpid):
        t = self.trs[tpid]
        lp, lr, ls = t["m_LocalPosition"], t["m_LocalRotation"], t["m_LocalScale"]
        return umath.trs((lp["x"], lp["y"], lp["z"]), (lr["x"], lr["y"], lr["z"], lr["w"]), (ls["x"], ls["y"], ls["z"]))

    def world(self, tpid):
        if tpid in self._world:
            return self._world[tpid]
        local = self.local(tpid)
        p = self.parent_tr(tpid)
        m = umath.mul(self.world(p), local) if p is not None and p in self.trs else local
        self._world[tpid] = m
        return m

    def world_of_go(self, gpid):
        return self.world(self.go2tr[gpid])

    def relative(self, gpid, root):
        """the object's matrix in the space of root (a prefab's root object)"""
        if gpid == root:
            return list(umath.IDENT)
        return umath.mul(umath.inverse(self.world_of_go(root)), self.world_of_go(gpid))

    def path(self, gpid):
        if gpid in self._path:
            return self._path[gpid]
        tp = self.go2tr[gpid]
        parts = []
        while tp is not None and tp in self.trs:
            parts.append(self.gos[self.go_of_tr(tp)]["m_Name"])
            tp = self.parent_tr(tp)
        p = "/".join(reversed(parts))
        self._path[gpid] = p
        return p

    def node_path(self, gpid, root):
        """the object's path below root ("" for root itself)"""
        if gpid == root:
            return ""
        return self.path(gpid)[len(self.path(root)) + 1:]

    def active(self, gpid, upto=None):
        """active in the hierarchy (up to and including upto, when given)"""
        tp = self.go2tr[gpid]
        while tp is not None and tp in self.trs:
            g = self.go_of_tr(tp)
            if not self.gos[g].get("m_IsActive", 1):
                return False
            if g == upto:
                break
            tp = self.parent_tr(tp)
        return True

    def ancestors(self, gpid):
        """game object ids from the object itself up to its root"""
        out = []
        tp = self.go2tr[gpid]
        while tp is not None and tp in self.trs:
            out.append(self.go_of_tr(tp))
            tp = self.parent_tr(tp)
        return out

    def roots(self):
        return [self.go_of_tr(p) for p, t in self.trs.items() if not t["m_Father"]["m_PathID"]]

    def children(self, gpid):
        return [self.go_of_tr(c["m_PathID"]) for c in self.trs[self.go2tr[gpid]]["m_Children"] if c["m_PathID"] in self.trs]

    def walk(self, gpid, active_only=False):
        """the object and everything below it, depth first. active_only stops at an inactive child."""
        yield gpid
        for c in self.children(gpid):
            if active_only and not self.gos[c].get("m_IsActive", 1):
                continue
            yield from self.walk(c, active_only)

    def components(self, gpid):
        out = []
        for c in self.gos[gpid]["m_Component"]:
            pp = c["component"] if "component" in c else c.get("second", c)
            o = self.res(pp)
            if o is not None:
                out.append(o)
        return out

    def component(self, gpid, type_name):
        for o in self.components(gpid):
            if o.type.name == type_name:
                return o
        return None

    def find(self, name, under=None):
        """game objects named name (optionally below a path prefix)"""
        return [g for g, d in self.gos.items() if d["m_Name"] == name and (under is None or self.path(g).startswith(under))]

    def go_of(self, pptr, sf=None):
        """the game object a PPtr to a GameObject, Transform, or component names, or None"""
        if not pptr or not pptr.get("m_PathID"):
            return None
        o = self.res(pptr, sf)
        if o is None or o.assets_file is not self.sf:
            return None
        pid = o.path_id
        if pid in self.gos:
            return pid
        if pid in self.trs:
            return self.go_of_tr(pid)
        try:
            return o.read_typetree()["m_GameObject"]["m_PathID"]
        except Exception:
            return struct.unpack_from("<iq", o.get_raw_data(), 0)[1]

    # ------------------------------------------------------------------ prefabs of a bundle
    def container(self):
        """[(asset path, object)] of the bundle's AssetBundle container (empty for a plain serialized file)"""
        for o in self.O.values():
            if o.type.name == "AssetBundle":
                t = o.read_typetree()
                out = []
                for name, info in t.get("m_Container", []):
                    a = self.res(info["asset"])
                    if a is not None:
                        out.append((name, a))
                return out
        return []

    def prefabs(self):
        """{prefab name: root game object} from the container, else from the file's root objects"""
        out = {}
        for name, o in self.container():
            if o.type.name == "GameObject" and o.assets_file is self.sf:
                out.setdefault(self.gos[o.path_id]["m_Name"], o.path_id)
        if not out:
            for g in self.roots():
                out.setdefault(self.gos[g]["m_Name"], g)
        return out

    def prefab_by_asset(self, asset_path):
        """the root game object stored under this container path (case ignored), or None"""
        want = asset_path.replace("\\", "/").lower()
        for name, o in self.container():
            if name.lower() == want and o.type.name == "GameObject" and o.assets_file is self.sf:
                return o.path_id
        return None

    # ------------------------------------------------------------------ scripts
    def script_ref(self, mb):
        """the m_Script PPtr of a MonoBehaviour as (file id, path id)"""
        f = self.fields(mb)
        if f is not None and "m_Script" in f:
            return f["m_Script"]["m_FileID"], f["m_Script"]["m_PathID"]
        return struct.unpack_from("<iq", mb.get_raw_data(), 16)

    def script_info(self, mb):
        """(assembly, namespace, class) of a MonoBehaviour, ('?', '', '?') when its script is not readable"""
        k = self.key(mb)
        if k in self._script:
            return self._script[k]
        info = ("?", "", "?")
        try:
            fid, pid = self.script_ref(mb)
            f = self.file_of(mb.assets_file, fid)
            so = f.objects.get(pid) if f else None
            if so is not None:
                s = so.read()
                info = (getattr(s, "m_AssemblyName", "?") or "?", getattr(s, "m_Namespace", "") or "", s.m_ClassName)
        except Exception:
            pass
        self._script[k] = info
        return info

    def script_class(self, mb):
        return self.script_info(mb)[2]

    def scripts(self, gpid):
        return [(self.script_class(o), o) for o in self.components(gpid) if o.type.name == "MonoBehaviour"]

    def script(self, gpid, cls):
        for c, mb in self.scripts(gpid):
            if c == cls:
                return mb
        return None

    def script_with(self, gpid, *field_names):
        """the first MonoBehaviour on the object whose type tree has all these fields (a class and its subclasses
        alike), as (class, object, fields), or None"""
        for c, mb in self.scripts(gpid):
            f = self.fields(mb)
            if f is not None and all(n in f for n in field_names):
                return c, mb, f
        return None

    @staticmethod
    def mb_name(mb):
        raw = mb.get_raw_data()
        n = struct.unpack_from("<i", raw, 28)[0]
        return raw[32:32 + n].decode("utf-8", "replace")

    @staticmethod
    def mb_fields(mb):
        """the raw bytes of a MonoBehaviour after its m_Name (the script's own fields)"""
        raw = mb.get_raw_data()
        n = struct.unpack_from("<i", raw, 28)[0]
        p = (32 + n + 3) & ~3
        return raw[p:]
