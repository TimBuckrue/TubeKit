"""A small reader for .NET metadata (ECMA-335), in pure Python.

It reads the PE file, the metadata streams, and every metadata table. It decodes
signatures, constants, and custom attribute blobs. It never reads method bodies.
"""

import struct

__all__ = ["Assembly", "MetadataError", "SigReader"]


class MetadataError(Exception):
    pass


# Table ids.
MODULE, TYPEREF, TYPEDEF, FIELDPTR, FIELD, METHODPTR, METHOD, PARAMPTR, PARAM = range(9)
INTERFACEIMPL, MEMBERREF, CONSTANT, CUSTOMATTRIBUTE = 0x09, 0x0A, 0x0B, 0x0C
EVENTMAP, EVENTPTR, EVENT, PROPERTYMAP, PROPERTYPTR, PROPERTY = 0x12, 0x13, 0x14, 0x15, 0x16, 0x17
METHODSEMANTICS, METHODIMPL, MODULEREF, TYPESPEC, IMPLMAP = 0x18, 0x19, 0x1A, 0x1B, 0x1C
ASSEMBLY, ASSEMBLYREF, FILE, EXPORTEDTYPE = 0x20, 0x23, 0x26, 0x27
NESTEDCLASS, GENERICPARAM, METHODSPEC, GENERICPARAMCONSTRAINT = 0x29, 0x2A, 0x2B, 0x2C

CODED = {
    "TypeDefOrRef": (2, [TYPEDEF, TYPEREF, TYPESPEC]),
    "HasConstant": (2, [FIELD, PARAM, PROPERTY]),
    "HasCustomAttribute": (5, [METHOD, FIELD, TYPEREF, TYPEDEF, PARAM, INTERFACEIMPL, MEMBERREF,
                               MODULE, 0x0E, PROPERTY, EVENT, 0x11, MODULEREF, TYPESPEC, ASSEMBLY,
                               ASSEMBLYREF, FILE, EXPORTEDTYPE, 0x28, GENERICPARAM,
                               GENERICPARAMCONSTRAINT, METHODSPEC]),
    "HasFieldMarshal": (1, [FIELD, PARAM]),
    "HasDeclSecurity": (2, [TYPEDEF, METHOD, ASSEMBLY]),
    "MemberRefParent": (3, [TYPEDEF, TYPEREF, MODULEREF, METHOD, TYPESPEC]),
    "HasSemantics": (1, [EVENT, PROPERTY]),
    "MethodDefOrRef": (1, [METHOD, MEMBERREF]),
    "MemberForwarded": (1, [FIELD, METHOD]),
    "Implementation": (2, [FILE, ASSEMBLYREF, EXPORTEDTYPE]),
    "CustomAttributeType": (3, [None, None, METHOD, MEMBERREF, None]),
    "ResolutionScope": (2, [MODULE, MODULEREF, ASSEMBLYREF, TYPEREF]),
    "TypeOrMethodDef": (1, [TYPEDEF, METHOD]),
}

# Column kinds: 'u1', 'u2', 'u4' fixed; 'S' string, 'G' guid, 'B' blob heap index;
# an int is a simple index into that table; any other string is a coded index.
SCHEMA = {
    0x00: ["u2", "S", "G", "G", "G"],
    0x01: ["ResolutionScope", "S", "S"],
    0x02: ["u4", "S", "S", "TypeDefOrRef", FIELD, METHOD],
    0x03: [FIELD],
    0x04: ["u2", "S", "B"],
    0x05: [METHOD],
    0x06: ["u4", "u2", "u2", "S", "B", PARAM],
    0x07: [PARAM],
    0x08: ["u2", "u2", "S"],
    0x09: [TYPEDEF, "TypeDefOrRef"],
    0x0A: ["MemberRefParent", "S", "B"],
    0x0B: ["u1", "u1", "HasConstant", "B"],
    0x0C: ["HasCustomAttribute", "CustomAttributeType", "B"],
    0x0D: ["HasFieldMarshal", "B"],
    0x0E: ["u2", "HasDeclSecurity", "B"],
    0x0F: ["u2", "u4", TYPEDEF],
    0x10: ["u4", FIELD],
    0x11: ["B"],
    0x12: [TYPEDEF, EVENT],
    0x13: [EVENT],
    0x14: ["u2", "S", "TypeDefOrRef"],
    0x15: [TYPEDEF, PROPERTY],
    0x16: [PROPERTY],
    0x17: ["u2", "S", "B"],
    0x18: ["u2", METHOD, "HasSemantics"],
    0x19: [TYPEDEF, "MethodDefOrRef", "MethodDefOrRef"],
    0x1A: ["S"],
    0x1B: ["B"],
    0x1C: ["u2", "MemberForwarded", "S", MODULEREF],
    0x1D: ["u4", FIELD],
    0x1E: ["u4", "u4"],
    0x1F: ["u4"],
    0x20: ["u4", "u2", "u2", "u2", "u2", "u4", "B", "S", "S"],
    0x21: ["u4"],
    0x22: ["u4", "u4", "u4"],
    0x23: ["u2", "u2", "u2", "u2", "u4", "B", "S", "S", "B"],
    0x24: ["u4", ASSEMBLYREF],
    0x25: ["u4", "u4", "u4", ASSEMBLYREF],
    0x26: ["u4", "S", "B"],
    0x27: ["u4", "u4", "S", "S", "Implementation"],
    0x28: ["u4", "u4", "S", "Implementation"],
    0x29: [TYPEDEF, TYPEDEF],
    0x2A: ["u2", "u2", "TypeOrMethodDef", "S"],
    0x2B: ["MethodDefOrRef", "B"],
    0x2C: [GENERICPARAM, "TypeDefOrRef"],
}

# Element types.
ELEMENT_PRIMS = {
    0x01: "void", 0x02: "bool", 0x03: "char", 0x04: "sbyte", 0x05: "byte", 0x06: "short",
    0x07: "ushort", 0x08: "int", 0x09: "uint", 0x0A: "long", 0x0B: "ulong", 0x0C: "float",
    0x0D: "double", 0x0E: "string", 0x16: "TypedReference", 0x18: "IntPtr", 0x19: "UIntPtr",
    0x1C: "object",
}
PRIM_CLR = {
    "void": "System.Void", "bool": "System.Boolean", "char": "System.Char", "sbyte": "System.SByte",
    "byte": "System.Byte", "short": "System.Int16", "ushort": "System.UInt16", "int": "System.Int32",
    "uint": "System.UInt32", "long": "System.Int64", "ulong": "System.UInt64", "float": "System.Single",
    "double": "System.Double", "string": "System.String", "TypedReference": "System.TypedReference",
    "IntPtr": "System.IntPtr", "UIntPtr": "System.UIntPtr", "object": "System.Object",
}
CLR_PRIM = {v: k for k, v in PRIM_CLR.items()}


class SigReader:
    """Reads one signature blob. Types are returned as tuples:

    ('P', name)                 primitive, C# keyword name
    ('T', clr_full_name, scope) named type, CLR name with '+' for nesting; scope is
                                the assembly name that defines it, as far as known
    ('G', named, (args...))     generic instance
    ('V', n) / ('M', n)         type or method generic parameter
    ('&', t) ('*', t) ('[]', t) ('[,]', t, rank)
    ('mod', required, named, t) custom modifier
    """

    def __init__(self, asm, data):
        self.asm = asm
        self.d = data
        self.p = 0

    def u1(self):
        b = self.d[self.p]
        self.p += 1
        return b

    def cu(self):
        d, p = self.d, self.p
        b0 = d[p]
        if b0 & 0x80 == 0:
            self.p = p + 1
            return b0
        if b0 & 0xC0 == 0x80:
            self.p = p + 2
            return ((b0 & 0x3F) << 8) | d[p + 1]
        self.p = p + 4
        return ((b0 & 0x1F) << 24) | (d[p + 1] << 16) | (d[p + 2] << 8) | d[p + 3]

    def type_def_or_ref(self):
        v = self.cu()
        tag, idx = v & 3, v >> 2
        return self.asm.type_from_token((TYPEDEF, TYPEREF, TYPESPEC)[tag], idx)

    def type(self):
        e = self.u1()
        if e in ELEMENT_PRIMS:
            return ("P", ELEMENT_PRIMS[e])
        if e == 0x11 or e == 0x12:  # VALUETYPE, CLASS
            return self.type_def_or_ref()
        if e == 0x0F:
            return ("*", self.type())
        if e == 0x10:
            return ("&", self.type())
        if e == 0x1D:
            return ("[]", self.type())
        if e == 0x13:
            return ("V", self.cu())
        if e == 0x1E:
            return ("M", self.cu())
        if e == 0x15:
            gen = self.type()
            n = self.cu()
            return ("G", gen, tuple(self.type() for _ in range(n)))
        if e == 0x14:
            t = self.type()
            rank = self.cu()
            nsizes = self.cu()
            for _ in range(nsizes):
                self.cu()
            nlo = self.cu()
            for _ in range(nlo):
                self.cu()
            return ("[,]", t, rank)
        if e == 0x1F or e == 0x20:
            mod = self.type_def_or_ref()
            return ("mod", e == 0x1F, mod, self.type())
        if e == 0x1B:  # FNPTR
            self.method_sig()
            return ("P", "delegate*")
        if e == 0x45:  # PINNED
            return self.type()
        if e == 0x41:  # SENTINEL
            return self.type()
        raise MetadataError("unknown element type 0x%02x" % e)

    def method_sig(self):
        """Returns (callconv, generic_count, ret, [params])."""
        cc = self.u1()
        gc = self.cu() if cc & 0x10 else 0
        n = self.cu()
        ret = self.type()
        params = []
        for _ in range(n):
            if self.p < len(self.d) and self.d[self.p] == 0x41:
                self.p += 1
            params.append(self.type())
        return cc, gc, ret, params

    def field_sig(self):
        cc = self.u1()
        if cc & 0x0F != 0x06:
            raise MetadataError("not a field signature")
        return self.type()

    def property_sig(self):
        cc = self.u1()
        n = self.cu()
        t = self.type()
        return cc, t, [self.type() for _ in range(n)]


def _section_offset(sections, rva):
    for va, vsize, raw, rawsize in sections:
        if va <= rva < va + max(vsize, rawsize):
            return rva - va + raw
    raise MetadataError("RVA 0x%x is outside every section" % rva)


class Assembly:
    """One .NET assembly file, with its metadata tables decoded into rows."""

    def __init__(self, path, data=None):
        self.path = path
        if data is None:
            with open(path, "rb") as f:
                data = f.read()
        self.data = data
        self._str_cache = {}
        self._parse_pe()
        self._parse_tables()
        a = self.tables[ASSEMBLY]
        if a:
            r = a[0]
            self.name = self.string(r[7])
            self.version = "%d.%d.%d.%d" % (r[1], r[2], r[3], r[4])
        else:
            self.name = self.string(self.tables[MODULE][0][1]).rsplit(".", 1)[0]
            self.version = ""
        self.mvid = self.guid(self.tables[MODULE][0][2]) if self.tables[MODULE] else ""
        self._indexes_built = False

    # ---- PE and heaps -------------------------------------------------------

    def _parse_pe(self):
        d = self.data
        if d[:2] != b"MZ":
            raise MetadataError("not a PE file")
        pe = struct.unpack_from("<I", d, 0x3C)[0]
        if d[pe:pe + 4] != b"PE\0\0":
            raise MetadataError("no PE signature")
        nsec, = struct.unpack_from("<H", d, pe + 6)
        opt_size, = struct.unpack_from("<H", d, pe + 20)
        opt = pe + 24
        magic, = struct.unpack_from("<H", d, opt)
        dd = opt + (96 if magic == 0x10B else 112)
        if magic not in (0x10B, 0x20B):
            raise MetadataError("unknown optional header")
        cli_rva, cli_size = struct.unpack_from("<II", d, dd + 14 * 8)
        if cli_rva == 0:
            raise MetadataError("not a .NET assembly (no CLI header)")
        secs = []
        so = opt + opt_size
        for i in range(nsec):
            vsize, va, rawsize, raw = struct.unpack_from("<IIII", d, so + i * 40 + 8)
            secs.append((va, vsize, raw, rawsize))
        cli = _section_offset(secs, cli_rva)
        md_rva, md_size = struct.unpack_from("<II", d, cli + 8)
        md = _section_offset(secs, md_rva)
        if struct.unpack_from("<I", d, md)[0] != 0x424A5342:
            raise MetadataError("bad metadata signature")
        vlen, = struct.unpack_from("<I", d, md + 12)
        p = md + 16 + vlen
        nstreams, = struct.unpack_from("<H", d, p + 2)
        p += 4
        self.streams = {}
        for _ in range(nstreams):
            off, size = struct.unpack_from("<II", d, p)
            p += 8
            end = d.index(b"\0", p)
            name = d[p:end].decode("ascii")
            p = (end + 4) & ~3
            self.streams[name] = (md + off, size)
        self.str_off = self.streams.get("#Strings", (0, 0))[0]
        self.blob_off = self.streams.get("#Blob", (0, 0))[0]
        self.guid_off = self.streams.get("#GUID", (0, 0))[0]

    def string(self, i):
        s = self._str_cache.get(i)
        if s is None:
            if i == 0:
                s = ""
            else:
                start = self.str_off + i
                end = self.data.index(b"\0", start)
                s = self.data[start:end].decode("utf-8", "replace")
            self._str_cache[i] = s
        return s

    def blob(self, i):
        d = self.data
        p = self.blob_off + i
        b0 = d[p]
        if b0 & 0x80 == 0:
            n, p = b0, p + 1
        elif b0 & 0xC0 == 0x80:
            n, p = ((b0 & 0x3F) << 8) | d[p + 1], p + 2
        else:
            n, p = ((b0 & 0x1F) << 24) | (d[p + 1] << 16) | (d[p + 2] << 8) | d[p + 3], p + 4
        return d[p:p + n]

    def guid(self, i):
        if i == 0:
            return ""
        b = self.data[self.guid_off + (i - 1) * 16:self.guid_off + i * 16]
        a, b2, c = struct.unpack_from("<IHH", b)
        rest = b[8:].hex()
        return "%08x-%04x-%04x-%s-%s" % (a, b2, c, rest[:4], rest[4:])

    # ---- Tables -------------------------------------------------------------

    def _parse_tables(self):
        if "#~" in self.streams:
            off, _ = self.streams["#~"]
        elif "#-" in self.streams:
            off, _ = self.streams["#-"]
        else:
            raise MetadataError("no metadata table stream")
        d = self.data
        heap_sizes = d[off + 6]
        valid, = struct.unpack_from("<Q", d, off + 8)
        p = off + 24
        rows = [0] * 64
        for t in range(64):
            if valid >> t & 1:
                rows[t] = struct.unpack_from("<I", d, p)[0]
                p += 4
        if heap_sizes & 0x40:
            p += 4
        self.row_counts = rows
        ssize = 4 if heap_sizes & 1 else 2
        gsize = 4 if heap_sizes & 2 else 2
        bsize = 4 if heap_sizes & 4 else 2

        def coded_size(name):
            bits, tabs = CODED[name]
            m = max((rows[t] for t in tabs if t is not None), default=0)
            return 2 if m < (1 << (16 - bits)) else 4

        self.tables = {}
        self._coded_cols = {}
        for t in range(64):
            if not (valid >> t & 1):
                if t in SCHEMA:
                    self.tables[t] = []
                continue
            if t not in SCHEMA:
                raise MetadataError("unsupported metadata table 0x%02x" % t)
            fmt = "<"
            coded = []
            for ci, col in enumerate(SCHEMA[t]):
                if col == "u1":
                    size = 1
                elif col == "u2":
                    size = 2
                elif col == "u4":
                    size = 4
                elif col == "S":
                    size = ssize
                elif col == "G":
                    size = gsize
                elif col == "B":
                    size = bsize
                elif isinstance(col, int):
                    size = 2 if rows[col] < 65536 else 4
                else:
                    size = coded_size(col)
                    coded.append((ci, col))
                fmt += {1: "B", 2: "H", 4: "I"}[size]
            st = struct.Struct(fmt)
            n = rows[t]
            raw = d[p:p + st.size * n]
            p += st.size * n
            tab = []
            if coded:
                decoders = [(ci,) + CODED[name] for ci, name in coded]
                for r in st.iter_unpack(raw):
                    r = list(r)
                    for ci, bits, tabs in decoders:
                        v = r[ci]
                        r[ci] = (tabs[v & ((1 << bits) - 1)], v >> bits)
                    tab.append(tuple(r))
            else:
                tab = list(st.iter_unpack(raw))
            self.tables[t] = tab
        for t in SCHEMA:
            self.tables.setdefault(t, [])

    def row(self, table, idx):
        """1-based row access."""
        return self.tables[table][idx - 1]

    def _deref(self, ptr_table, idx):
        pt = self.tables[ptr_table]
        if pt:
            return pt[idx - 1][0]
        return idx

    def _range(self, owner_table, owner_row, col, target_table, ptr_table):
        rows = self.tables[owner_table]
        start = rows[owner_row - 1][col]
        if owner_row < len(rows):
            end = rows[owner_row][col]
        else:
            end = len(self.tables[ptr_table] or self.tables[target_table]) + 1
        return [self._deref(ptr_table, i) for i in range(start, end)]

    def type_fields(self, td):
        return self._range(TYPEDEF, td, 4, FIELD, FIELDPTR)

    def type_methods(self, td):
        return self._range(TYPEDEF, td, 5, METHOD, METHODPTR)

    def method_params(self, md):
        return self._range(METHOD, md, 5, PARAM, PARAMPTR)

    # ---- Indexes ------------------------------------------------------------

    def build_indexes(self):
        if self._indexes_built:
            return
        self._indexes_built = True
        T = self.tables
        self.nested_parent = {}
        self.nested_children = {}
        for nested, enclosing in T[NESTEDCLASS]:
            self.nested_parent[nested] = enclosing
            self.nested_children.setdefault(enclosing, []).append(nested)
        self.method_owner = {}
        self.field_owner = {}
        for td in range(1, len(T[TYPEDEF]) + 1):
            for m in self.type_methods(td):
                self.method_owner[m] = td
            for f in self.type_fields(td):
                self.field_owner[f] = td
        self.cattrs = {}
        for parent, ctor, value in T[CUSTOMATTRIBUTE]:
            self.cattrs.setdefault(parent, []).append((ctor, value))
        self.constants = {}
        for etype, _pad, parent, value in T[CONSTANT]:
            self.constants[parent] = (etype, value)
        self.interfaces = {}
        for cls, iface in T[INTERFACEIMPL]:
            self.interfaces.setdefault(cls, []).append(iface)
        self.semantics_of_method = {}
        self.semantics_of_assoc = {}
        for sem, method, assoc in T[METHODSEMANTICS]:
            self.semantics_of_method[method] = (sem, assoc)
            self.semantics_of_assoc.setdefault(assoc, []).append((sem, method))
        self.method_impls = {}
        for cls, body, decl in T[METHODIMPL]:
            self.method_impls.setdefault(body, []).append(decl)
        self.generic_params = {}
        for i, (num, flags, owner, name) in enumerate(T[GENERICPARAM], 1):
            self.generic_params.setdefault(owner, []).append((num, flags, self.string(name), i))
        for v in self.generic_params.values():
            v.sort()
        self.gp_constraints = {}
        for owner, c in T[GENERICPARAMCONSTRAINT]:
            self.gp_constraints.setdefault(owner, []).append(c)
        self.type_props = {}
        pm = T[PROPERTYMAP]
        for i, (td, start) in enumerate(pm):
            end = pm[i + 1][1] if i + 1 < len(pm) else len(T[PROPERTYPTR] or T[PROPERTY]) + 1
            self.type_props[td] = [self._deref(PROPERTYPTR, j) for j in range(start, end)]
        self.type_events = {}
        em = T[EVENTMAP]
        for i, (td, start) in enumerate(em):
            end = em[i + 1][1] if i + 1 < len(em) else len(T[EVENTPTR] or T[EVENT]) + 1
            self.type_events[td] = [self._deref(EVENTPTR, j) for j in range(start, end)]
        self.typedef_by_name = {}
        for td in range(1, len(T[TYPEDEF]) + 1):
            self.typedef_by_name[self.typedef_fullname(td)] = td
        self.exported_by_name = {}
        for i, (flags, tdid, name, ns, impl) in enumerate(T[EXPORTEDTYPE], 1):
            self.exported_by_name[self._exported_fullname(i)] = i

    def _exported_fullname(self, i):
        flags, tdid, name, ns, impl = self.tables[EXPORTEDTYPE][i - 1]
        if impl[0] == EXPORTEDTYPE:
            return self._exported_fullname(impl[1]) + "+" + self.string(name)
        ns = self.string(ns)
        return (ns + "." if ns else "") + self.string(name)

    def exported_target(self, fullname):
        """The assembly name a forwarded type lives in, or None."""
        i = self.exported_by_name.get(fullname)
        while i is not None:
            impl = self.tables[EXPORTEDTYPE][i - 1][4]
            if impl[0] == ASSEMBLYREF:
                return self.string(self.tables[ASSEMBLYREF][impl[1] - 1][6])
            if impl[0] == EXPORTEDTYPE:
                i = impl[1]
                continue
            return None
        return None

    # ---- Names and types ----------------------------------------------------

    def typedef_fullname(self, td):
        if not self._indexes_built:
            self.build_indexes()
        flags, name, ns, extends, fl, ml = self.tables[TYPEDEF][td - 1]
        parent = self.nested_parent.get(td)
        if parent:
            return self.typedef_fullname(parent) + "+" + self.string(name)
        ns = self.string(ns)
        return (ns + "." if ns else "") + self.string(name)

    def typeref_info(self, tr):
        """Returns (clr_full_name, scope_assembly_name)."""
        scope, name, ns = self.tables[TYPEREF][tr - 1]
        name = self.string(name)
        if scope[0] == TYPEREF and scope[1]:
            pn, ps = self.typeref_info(scope[1])
            return pn + "+" + name, ps
        ns = self.string(ns)
        full = (ns + "." if ns else "") + name
        if scope[0] == ASSEMBLYREF and scope[1]:
            return full, self.string(self.tables[ASSEMBLYREF][scope[1] - 1][6])
        return full, self.name

    def type_from_token(self, table, idx):
        if table == TYPEDEF:
            full = self.typedef_fullname(idx)
            return CLR_PRIM_T(full) or ("T", full, self.name)
        if table == TYPEREF:
            full, scope = self.typeref_info(idx)
            return CLR_PRIM_T(full) or ("T", full, scope)
        if table == TYPESPEC:
            return SigReader(self, self.blob(self.tables[TYPESPEC][idx - 1][0])).type()
        raise MetadataError("bad type token")

    def coded_type(self, coded):
        table, idx = coded
        if idx == 0:
            return None
        return self.type_from_token(table, idx)

    # ---- Custom attributes --------------------------------------------------

    def attribute_ctor(self, ctor):
        """Returns (attribute_type_full_name, ctor_param_types)."""
        table, idx = ctor
        if table == METHOD:
            owner = self.method_owner[idx]
            full = self.typedef_fullname(owner)
            sig = self.blob(self.tables[METHOD][idx - 1][4])
        else:
            parent, name, sigi = self.tables[MEMBERREF][idx - 1]
            t = self.type_from_token(*parent) if parent[0] in (TYPEDEF, TYPEREF, TYPESPEC) else None
            if t and t[0] == "G":
                t = t[1]
            full = t[1] if t and t[0] == "T" else "?"
            sig = self.blob(sigi)
        try:
            _cc, _gc, _ret, params = SigReader(self, sig).method_sig()
        except (MetadataError, IndexError):
            params = None
        return full, params

    def attributes(self, parent):
        """List of (full_name, fixed_args or None, named_args dict or None)."""
        self.build_indexes()
        out = []
        for ctor, value in self.cattrs.get(parent, ()):
            full, params = self.attribute_ctor(ctor)
            fixed, named = decode_attribute_value(self.blob(value), params)
            out.append((full, fixed, named))
        return out

    def attribute_names(self, parent):
        self.build_indexes()
        return [self.attribute_ctor(ctor)[0] for ctor, _v in self.cattrs.get(parent, ())]


def CLR_PRIM_T(full):
    p = CLR_PRIM.get(full)
    return ("P", p) if p else None


class _Stop(Exception):
    pass


def _ser_string(d, p):
    b0 = d[p]
    if b0 == 0xFF:
        return None, p + 1
    if b0 & 0x80 == 0:
        n, p = b0, p + 1
    elif b0 & 0xC0 == 0x80:
        n, p = ((b0 & 0x3F) << 8) | d[p + 1], p + 2
    else:
        n, p = ((b0 & 0x1F) << 24) | (d[p + 1] << 16) | (d[p + 2] << 8) | d[p + 3], p + 4
    return d[p:p + n].decode("utf-8", "replace"), p + n


_FIXED = {"bool": "<?", "char": "<H", "sbyte": "<b", "byte": "<B", "short": "<h", "ushort": "<H",
          "int": "<i", "uint": "<I", "long": "<q", "ulong": "<Q", "float": "<f", "double": "<d"}
_ELEM_NAME = {0x02: "bool", 0x03: "char", 0x04: "sbyte", 0x05: "byte", 0x06: "short", 0x07: "ushort",
              0x08: "int", 0x09: "uint", 0x0A: "long", 0x0B: "ulong", 0x0C: "float", 0x0D: "double",
              0x0E: "string", 0x50: "Type", 0x51: "object"}


class TypeName(str):
    """A System.Type argument in an attribute, kept apart from plain strings."""


def _read_value(d, p, kind):
    if kind in _FIXED:
        f = _FIXED[kind]
        v = struct.unpack_from(f, d, p)[0]
        if kind == "char":
            v = chr(v)
        return v, p + struct.calcsize(f)
    if kind == "string":
        return _ser_string(d, p)
    if kind == "Type":
        s, p = _ser_string(d, p)
        return (TypeName(s) if s is not None else None), p
    raise _Stop()


def _param_kind(t):
    if t[0] == "P" and t[1] in _FIXED or t == ("P", "string"):
        return t[1]
    if t[0] == "T" and t[1] == "System.Type":
        return "Type"
    if t[0] == "[]":
        inner = _param_kind(t[1])
        return ("array", inner)
    raise _Stop()


def decode_attribute_value(d, params):
    """Decodes fixed and named arguments when every argument type is known.

    Returns (fixed_list or None, named_dict or None). Enum arguments stop the decode,
    since their size needs the enum's own assembly.
    """
    if params is None or len(d) < 2 or d[0] != 1 or d[1] != 0:
        return None, None
    p = 2
    fixed = []
    try:
        for t in params:
            k = _param_kind(t)
            if isinstance(k, tuple):
                n = struct.unpack_from("<i", d, p)[0]
                p += 4
                if n < 0:
                    fixed.append(None)
                    continue
                arr = []
                for _ in range(n):
                    v, p = _read_value(d, p, k[1])
                    arr.append(v)
                fixed.append(arr)
            else:
                v, p = _read_value(d, p, k)
                fixed.append(v)
    except (_Stop, struct.error, IndexError):
        return None, None
    named = {}
    try:
        n = struct.unpack_from("<H", d, p)[0]
        p += 2
        for _ in range(n):
            p += 1  # field or property
            et = d[p]
            p += 1
            if et == 0x1D:
                raise _Stop()
            kind = _ELEM_NAME.get(et)
            if kind is None or kind == "object":
                raise _Stop()
            name, p = _ser_string(d, p)
            v, p = _read_value(d, p, kind)
            named[name] = v
    except (_Stop, struct.error, IndexError):
        return fixed, None
    return fixed, named
