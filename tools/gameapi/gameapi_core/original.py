"""What the original game defines, so gameapi can label what RETUBED added.

The original game is an IL2CPP build. Its global-metadata.dat (inside the APK that every RETUBED install
keeps in recompdata\\game\\source) names every type and member the game shipped with. This module reads
only those names. It reads no code.

When that file cannot be read, or its layout is not one this module knows, gameapi falls back to RETUBED's
naming rules (see NAME_RULES) and says so in the manifest.
"""

import os
import re
import struct
import zipfile

SANITY = 0xFAB11BAF
METADATA_IN_APK = "assets/bin/Data/Managed/Metadata/global-metadata.dat"

# Section order in the header, the same in every metadata version this module reads.
S_STRING, S_EVENTS, S_PROPERTIES, S_METHODS, S_FIELDS, S_TYPEDEFS, S_IMAGES = 2, 3, 4, 5, 11, 19, 20

# Record layouts this module knows, by record size. Each is checked against the data before use.
TYPEDEF_LAYOUTS = {
    # Metadata 38 and 39 (Unity 6): name, namespace, byval type, declaring type, parent: int32.
    # generic container: int16. flags: uint32. field, method, event, property, nested, interface,
    # vtable, interface offset starts: int32. method, property, field, event, nested, vtable,
    # interface, interface offset counts: uint16. bitfield, token: uint32.
    82: {"name": 0, "namespace": 4, "byval": 8, "declaring": 12, "field_start": 26, "method_start": 30,
         "event_start": 34, "property_start": 38, "method_count": 58, "property_count": 60,
         "field_count": 62, "event_count": 64, "token": 78},
}
MEMBER_SIZES = {"method": 32, "field": 12, "property": 20, "event": 24}


class OriginalError(Exception):
    pass


def converter_name(original):
    """The name RETUBED's converter gives a compiler-generated name.

    Each < becomes CG_, each > and | becomes _, and a trailing _ is dropped:
    <Update>g__Local|5_0 -> CG_Update_g__Local_5_0, <>c__DisplayClass9_0 -> CG__c__DisplayClass9_0,
    <<Outer>g__Local|0>d -> CG_CG_Outer_g__Local_0_d, <PrivateImplementationDetails> -> CG_PrivateImplementationDetails.
    """
    return original.replace("<", "CG_").replace(">", "_").replace("|", "_").rstrip("_")


def shape_tokens(name, original=None, keep_numbers=False):
    """Parts of a compiler-generated name that both spellings contain, without ordinal numbers.

    Both <Update>g__Local|5_0 and CG_Update_g__Local_5_0 contain "Update" and "g__Local". The numbers are
    left out, because a different build of the same source may number these differently.
    """
    if original:
        parts = re.split(r"[<>|]", original)
    else:
        rest = name
        while rest.startswith("CG_"):
            rest = rest[3:]
        m = re.match(r"^(\w*?)_([a-z]__\w+)$", rest)
        if m and not keep_numbers:
            # The compiler's ordinal follows the marker: g__Local_5_0 is g__Local|5_0.
            parts = [m.group(1), re.sub(r"_\d+(?:_\d+)*$", "", m.group(2))]
        elif m:
            parts = [m.group(1), m.group(2)]
        else:
            parts = [rest]
    expanded = []
    for p in parts:
        # A name the compiler made during the rebuild can wrap a converter name, as in
        # <CG_Outer_b__1>b__5_0. Use the shape of the inner name, never its CG_ spelling.
        if p.startswith("CG_"):
            expanded += shape_tokens(p, keep_numbers=keep_numbers)
        else:
            expanded.append(p)
    out = []
    for p in expanded:
        if not keep_numbers:
            p = re.sub(r"\d+(?:_\d+)*$", "", p)
        if len(p) >= 2 and p not in out:
            out.append(p)
    return out


class OriginalGame:
    """Names in the original game: per assembly and type, its methods, fields, properties, and events."""

    def __init__(self):
        self.types = {}          # (assembly, clr full name) -> {"method": set, "field": ..., ...}
        self.assemblies = set()
        self.generated = {}      # converter name -> original compiler-generated name
        self.source = ""
        self.version = None

    @classmethod
    def from_names(cls, assemblies, types, generated_names=(), source="names given"):
        """For tests and for a list shipped with a release: types maps (asm, clr) to member name sets."""
        o = cls()
        o.assemblies = set(assemblies)
        for key, members in types.items():
            o.types[key] = {k: set(members.get(k, ())) for k in ("method", "field", "property", "event")}
        for g in generated_names:
            o.generated[converter_name(g)] = g
        o.source = source
        return o

    @classmethod
    def from_file(cls, path):
        if path.lower().endswith(".apk") or zipfile.is_zipfile(path):
            with zipfile.ZipFile(path) as z:
                try:
                    data = z.read(METADATA_IN_APK)
                except KeyError:
                    raise OriginalError("%s has no %s" % (os.path.basename(path), METADATA_IN_APK))
        else:
            with open(path, "rb") as f:
                data = f.read()
        o = cls()
        o._parse(data)
        o.source = os.path.basename(path)
        return o

    # ---- parsing ------------------------------------------------------------

    def _parse(self, d):
        if len(d) < 64 or struct.unpack_from("<I", d, 0)[0] != SANITY:
            raise OriginalError("not an IL2CPP global-metadata.dat")
        self.version = struct.unpack_from("<i", d, 4)[0]
        if self.version >= 38:
            first = struct.unpack_from("<i", d, 8)[0]
            n = (first - 8) // 12
            secs = [struct.unpack_from("<3i", d, 8 + 12 * k) for k in range(n)]
        else:
            raise OriginalError("metadata version %d is not supported" % self.version)
        if len(secs) <= S_IMAGES:
            raise OriginalError("too few metadata sections")

        so, ss, _sc = secs[S_STRING]

        def string(i):
            if not 0 <= i < ss:
                raise OriginalError("string index out of range")
            e = d.index(b"\0", so + i)
            return d[so + i:e].decode("utf-8", "replace")

        to, tsz, tc = secs[S_TYPEDEFS]
        if not tc or tsz % tc:
            raise OriginalError("type definition section is malformed")
        lay = TYPEDEF_LAYOUTS.get(tsz // tc)
        if lay is None:
            raise OriginalError("unknown type definition layout (%d bytes, metadata %d)" % (tsz // tc, self.version))

        def section(k, kind):
            off, size, count = secs[k]
            if count and size // count != MEMBER_SIZES[kind]:
                raise OriginalError("unknown %s layout (%d bytes)" % (kind, size // count))
            return off, count

        mo, mc = section(S_METHODS, "method")
        fo, fc = section(S_FIELDS, "field")
        po, pc = section(S_PROPERTIES, "property")
        eo, ec = section(S_EVENTS, "event")

        def rec(i):
            base = to + i * (tsz // tc)
            g = lambda f, fmt="<i": struct.unpack_from(fmt, d, base + lay[f])[0]
            return {
                "name": g("name"), "namespace": g("namespace"), "byval": g("byval"),
                "declaring": g("declaring"), "token": g("token", "<I"),
                "method": (g("method_start"), g("method_count", "<H")),
                "field": (g("field_start"), g("field_count", "<H")),
                "property": (g("property_start"), g("property_count", "<H")),
                "event": (g("event_start"), g("event_count", "<H")),
            }

        recs = [rec(i) for i in range(tc)]
        # Checks: every type token is a TypeDef token, every member range lies in its section, and
        # (when type indexes fit in 16 bits) each method names its own declaring type.
        limits = {"method": (mo, mc, 32), "field": (fo, fc, 12), "property": (po, pc, 20), "event": (eo, ec, 24)}
        for i, r in enumerate(recs):
            if r["token"] >> 24 != 0x02:
                raise OriginalError("type definition %d has no TypeDef token" % i)
            for kind, (start, count) in ((k, r[k]) for k in limits):
                if count and not (0 <= start and start + count <= limits[kind][1]):
                    raise OriginalError("%s range of type %d is out of range" % (kind, i))
            if tc <= 0xFFFF and r["method"][1]:
                s0 = r["method"][0]
                decl = struct.unpack_from("<H", d, mo + 32 * s0 + 4)[0]
                if decl != i:
                    raise OriginalError("method %d does not belong to type %d" % (s0, i))
        for kind, tok in (("field", 0x04), ("property", 0x17), ("event", 0x14)):
            off, count, size = limits[kind]
            for j in range(0, count, max(1, count // 200)):
                if struct.unpack_from("<I", d, off + j * size + size - 4)[0] >> 24 != tok:
                    raise OriginalError("%s records are not laid out as expected" % kind)

        by_byval = {r["byval"]: i for i, r in enumerate(recs)}
        names = {}

        def full(i, depth=0):
            if i in names:
                return names[i]
            r = recs[i]
            parent = by_byval.get(r["declaring"]) if r["declaring"] >= 0 else None
            if parent is not None and depth < 32:
                n = full(parent, depth + 1) + "+" + string(r["name"])
            else:
                ns = string(r["namespace"])
                n = (ns + "." if ns else "") + string(r["name"])
            names[i] = n
            return n

        # Images give each type its assembly.
        io_, isz, icount = secs[S_IMAGES]
        asm_of = [None] * tc
        # Type indexes are 16 bits wide when fewer than 65536 types exist (metadata 38 and later).
        tfmt = "<2H" if tc <= 0xFFFF else "<2i"
        if icount and isz % icount == 0:
            size = isz // icount
            for k in range(icount):
                nm = struct.unpack_from("<i", d, io_ + k * size)[0]
                start, count = struct.unpack_from(tfmt, d, io_ + k * size + 8)
                asm = string(nm)
                asm = asm[:-4] if asm.lower().endswith(".dll") else asm
                self.assemblies.add(asm)
                for t in range(start, min(start + count, tc)):
                    asm_of[t] = asm
        if None in asm_of:
            raise OriginalError("image ranges do not cover every type")

        sizes = {"method": 32, "field": 12, "property": 20, "event": 24}
        offs = {"method": mo, "field": fo, "property": po, "event": eo}
        for i, r in enumerate(recs):
            members = {}
            for kind in sizes:
                start, count = r[kind]
                members[kind] = {string(struct.unpack_from("<i", d, offs[kind] + (start + j) * sizes[kind])[0])
                                 for j in range(count)} if count else set()
            self.types[(asm_of[i], full(i))] = members
            nm = string(r["name"])
            if nm.startswith("<"):
                self.generated[converter_name(nm)] = nm
        for kind in sizes:
            for j in range(limits[kind][1]):
                nm = string(struct.unpack_from("<i", d, offs[kind] + j * sizes[kind])[0])
                if nm.startswith("<"):
                    self.generated.setdefault(converter_name(nm), nm)

    # ---- queries ------------------------------------------------------------

    def knows_assembly(self, asm):
        return asm in self.assemblies

    def type_members(self, asm, clr):
        return self.types.get((asm, clr))


def find_original(retubed):
    """The original game's APK or metadata file in an install, or None."""
    if not retubed:
        return None
    src = os.path.join(retubed, "recompdata", "game", "source")
    if os.path.isdir(src):
        apks = sorted(f for f in os.listdir(src) if f.lower().endswith(".apk"))
        if apks:
            return os.path.join(src, apks[0])
    unpacked = os.path.join(retubed, "recompdata", "cache", "work", "unpack", "global-metadata.dat")
    if os.path.isfile(unpacked):
        return unpacked
    return None


# ---- RETUBED's naming rules, used when the original metadata is not available ----------------------

NAME_RULES = [
    "assemblies whose names start with PortTest",
    "namespaces with a PortCompat part, such as <Game>.PortCompat",
    "types named __Rewind, or starting with PortRaw_ or PortBits_",
    "members whose names start with Port, port, or Recomp followed by a capital letter, also after underscores",
]
_MEMBER_RULE = re.compile(r"^_*(Port|Recomp)[A-Z_]|^_*port[A-Z]")
_GENERATED = re.compile(r"^CG_")


def rule_type(asm, clr):
    """True when RETUBED's naming rules mark this type as RETUBED's own."""
    if asm.startswith("PortTest"):
        return True
    top = clr.split("+")[0]
    ns, _, name = top.rpartition(".")
    if "PortCompat" in ns.split("."):
        return True
    for part in clr.split("+"):
        simple = part.rpartition(".")[2]
        if simple == "__Rewind" or simple.startswith(("PortRaw_", "PortBits_")):
            return True
    return False


def rule_member(name):
    return bool(_MEMBER_RULE.match(name.rpartition(".")[2]))


def is_converter_name(name):
    return bool(_GENERATED.match(name))


def is_generated_type_name(clr):
    """True when any part of a CLR type name is compiler-generated, in either spelling."""
    for part in clr.split("+"):
        simple = part.rpartition(".")[2]
        if simple.startswith("CG_") or "<" in simple:
            return True
    return False


_KINDS = {"g": "local function", "b": "lambda", "d": "state machine", "k": "backing field",
          "c": "closure class", "f": "anonymous type", "e": "fixed buffer"}


def describe_converter_name(name, original=None):
    """(kind, outer member, original compiler name or None) for a CG_ name."""
    m = re.match(r"^CG_(?:CG_)*(\w*?)_([a-z])__(\w+?)(?:_(\d+)_(\d+))?$", name)
    kind, outer = "compiler-generated member", None
    if m:
        outer = m.group(1) or None
        kind = _KINDS.get(m.group(2), kind)
    return kind, outer, original
