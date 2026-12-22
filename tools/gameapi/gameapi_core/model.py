"""Turns metadata into type and member records: C# declarations, flags, and patch targets."""

import os
import re
import struct

from . import metadata as md
from . import original as ORIG
from .metadata import (Assembly, SigReader, MetadataError, TypeName, PRIM_CLR,
                       TYPEDEF, FIELD, METHOD, PARAM, PROPERTY, EVENT)

ACCESS = {0: "privatescope", 1: "private", 2: "private protected", 3: "internal",
          4: "protected", 5: "protected internal", 6: "public"}
TYPE_ACCESS = {0: "internal", 1: "public", 2: "public", 3: "private", 4: "protected",
               5: "internal", 6: "private protected", 7: "protected internal"}
ACCESS_RANK = {"privatescope": 0, "private": 1, "private protected": 2, "internal": 3,
               "protected": 4, "protected internal": 5, "public": 6}

UNITY_KINDS = {
    "UnityEngine.MonoBehaviour": "MonoBehaviour",
    "UnityEngine.ScriptableObject": "ScriptableObject",
    "UnityEngine.Component": "Component",
    "UnityEngine.Object": "UnityEngine.Object",
}

UNITY_MESSAGES = frozenset("""
Awake Start Update FixedUpdate LateUpdate OnEnable OnDisable OnDestroy OnValidate Reset
OnApplicationQuit OnApplicationPause OnApplicationFocus OnTriggerEnter OnTriggerExit OnTriggerStay
OnCollisionEnter OnCollisionExit OnCollisionStay OnTriggerEnter2D OnTriggerExit2D OnTriggerStay2D
OnCollisionEnter2D OnCollisionExit2D OnCollisionStay2D OnControllerColliderHit OnJointBreak
OnJointBreak2D OnParticleCollision OnParticleTrigger OnParticleSystemStopped OnBecameVisible
OnBecameInvisible OnGUI OnDrawGizmos OnDrawGizmosSelected OnRenderObject OnWillRenderObject
OnPreCull OnPreRender OnPostRender OnRenderImage OnAnimatorMove OnAnimatorIK OnAudioFilterRead
OnMouseDown OnMouseUp OnMouseUpAsButton OnMouseEnter OnMouseExit OnMouseOver OnMouseDrag
OnTransformParentChanged OnTransformChildrenChanged OnBeforeTransformParentChanged
OnRectTransformDimensionsChange OnCanvasGroupChanged OnCanvasHierarchyChanged OnDidApplyAnimationProperties
""".split())

OPERATORS = {
    "op_Addition": "+", "op_Subtraction": "-", "op_Multiply": "*", "op_Division": "/",
    "op_Modulus": "%", "op_BitwiseAnd": "&", "op_BitwiseOr": "|", "op_ExclusiveOr": "^",
    "op_LeftShift": "<<", "op_RightShift": ">>", "op_UnsignedRightShift": ">>>",
    "op_Equality": "==", "op_Inequality": "!=", "op_LessThan": "<", "op_GreaterThan": ">",
    "op_LessThanOrEqual": "<=", "op_GreaterThanOrEqual": ">=", "op_UnaryNegation": "-",
    "op_UnaryPlus": "+", "op_LogicalNot": "!", "op_OnesComplement": "~", "op_Increment": "++",
    "op_Decrement": "--", "op_True": "true", "op_False": "false",
}

# Attributes that say nothing useful on a declaration.
NOISE_ATTRS = frozenset("""
System.Runtime.CompilerServices.CompilerGeneratedAttribute
System.Runtime.CompilerServices.NullableAttribute
System.Runtime.CompilerServices.NullableContextAttribute
System.Runtime.CompilerServices.IsReadOnlyAttribute
System.Runtime.CompilerServices.IsByRefLikeAttribute
System.Runtime.CompilerServices.ExtensionAttribute
System.Runtime.CompilerServices.RefSafetyRulesAttribute
System.Runtime.CompilerServices.TupleElementNamesAttribute
System.Runtime.CompilerServices.DynamicAttribute
System.Runtime.CompilerServices.AsyncStateMachineAttribute
System.Runtime.CompilerServices.IteratorStateMachineAttribute
System.Runtime.CompilerServices.AsyncIteratorStateMachineAttribute
System.Runtime.CompilerServices.IsUnmanagedAttribute
System.Runtime.CompilerServices.ScopedRefAttribute
System.Runtime.CompilerServices.SkipLocalsInitAttribute
System.Reflection.DefaultMemberAttribute
System.Diagnostics.DebuggerHiddenAttribute
System.Diagnostics.DebuggerStepThroughAttribute
System.Diagnostics.DebuggerBrowsableAttribute
System.Diagnostics.DebuggerDisplayAttribute
System.Diagnostics.DebuggerNonUserCodeAttribute
System.ParamArrayAttribute
Microsoft.CodeAnalysis.EmbeddedAttribute
""".split())

FIELD_ATTRS = {
    "UnityEngine.SerializeField": "SerializeField",
    "UnityEngine.SerializeReference": "SerializeReference",
    "UnityEngine.HideInInspector": "HideInInspector",
    "UnityEngine.Serialization.FormerlySerializedAsAttribute": "FormerlySerializedAs",
    "Sirenix.Serialization.OdinSerializeAttribute": "OdinSerialize",
    "System.ObsoleteAttribute": "Obsolete",
}

ASYNC_ATTRS = {
    "System.Runtime.CompilerServices.AsyncStateMachineAttribute": "async",
    "System.Runtime.CompilerServices.IteratorStateMachineAttribute": "iterator",
    "System.Runtime.CompilerServices.AsyncIteratorStateMachineAttribute": "async-iterator",
}


def strip_arity(name):
    i = name.find("`")
    return name if i < 0 else name[:i]


def arity(name):
    i = name.find("`")
    if i < 0:
        return 0
    try:
        return int(name[i + 1:])
    except ValueError:
        return 0


def is_generated_name(name):
    return name.startswith("<") or name.startswith("$") or "<" in name and ">" in name and "__" in name


def cs_string(s):
    out = []
    for ch in s:
        o = ord(ch)
        if ch == "\\":
            out.append("\\\\")
        elif ch == '"':
            out.append('\\"')
        elif ch == "\n":
            out.append("\\n")
        elif ch == "\r":
            out.append("\\r")
        elif ch == "\t":
            out.append("\\t")
        elif o < 32 or 0xD800 <= o <= 0xDFFF:
            out.append("\\u%04x" % o)
        else:
            out.append(ch)
    return '"' + "".join(out) + '"'


def cs_char(c):
    s = cs_string(c)[1:-1]
    return "'" + (s.replace('\\"', '"') if s != "'" else "\\'") + "'"


def fmt_float(v, single):
    if v != v:
        return ("float" if single else "double") + ".NaN"
    if v in (float("inf"), float("-inf")):
        return ("float" if single else "double") + (".PositiveInfinity" if v > 0 else ".NegativeInfinity")
    if single:
        for p in range(6, 10):
            s = "%.*g" % (p, v)
            if struct.unpack("<f", struct.pack("<f", float(s)))[0] == v:
                break
    else:
        s = repr(v)
    if "e" not in s and "." not in s and "inf" not in s:
        s += ".0" if not single else ""
    if "e" in s:
        s = s.replace("e+", "E+").replace("e-", "E-")
    return s + ("f" if single else "")


def decode_constant(etype, blob):
    """Returns (python_value, csharp_literal)."""
    fmt = {0x02: "<?", 0x03: "<H", 0x04: "<b", 0x05: "<B", 0x06: "<h", 0x07: "<H", 0x08: "<i",
           0x09: "<I", 0x0A: "<q", 0x0B: "<Q", 0x0C: "<f", 0x0D: "<d"}
    if etype == 0x0E:
        s = bytes(blob).decode("utf-16-le", "replace")
        return s, cs_string(s)
    if etype == 0x12:
        return None, "null"
    if etype in fmt:
        v = struct.unpack_from(fmt[etype], blob)[0]
        if etype == 0x02:
            return v, "true" if v else "false"
        if etype == 0x03:
            return chr(v), cs_char(chr(v))
        if etype == 0x0C:
            return v, fmt_float(v, True)
        if etype == 0x0D:
            return v, fmt_float(v, False)
        suffix = {0x09: "u", 0x0A: "L", 0x0B: "UL"}.get(etype, "")
        return v, str(v) + suffix
    return None, "?"


class Resolver:
    """Finds type definitions across the assemblies in one Managed folder."""

    def __init__(self, dirs):
        self.paths = {}
        for d in dirs:
            if not os.path.isdir(d):
                continue
            for f in os.listdir(d):
                if f.lower().endswith(".dll"):
                    self.paths.setdefault(f[:-4].lower(), os.path.join(d, f))
        self.cache = {}
        self._enum_cache = {}
        self._info_cache = {}
        self._ambiguous = None

    def get(self, name):
        if name is None:
            return None
        key = name.lower()
        if key in self.cache:
            return self.cache[key]
        a = None
        p = self.paths.get(key)
        if p:
            try:
                a = Assembly(p)
                a.build_indexes()
            except (MetadataError, OSError, struct.error, IndexError, ValueError):
                a = None
        self.cache[key] = a
        return a

    def add(self, asm):
        self.cache[asm.name.lower()] = asm

    def resolve(self, full, scope, depth=0):
        a = self.get(scope)
        if a is None or depth > 8:
            return None
        td = a.typedef_by_name.get(full)
        if td:
            return a, td
        fwd = a.exported_target(full)
        if fwd:
            return self.resolve(full, fwd, depth + 1)
        return None

    def type_info(self, full, scope):
        """(asm, td) plus cached facts: visibility chain and base type."""
        key = (full, scope)
        if key in self._info_cache:
            return self._info_cache[key]
        r = self.resolve(full, scope)
        self._info_cache[key] = r
        return r

    def base_of(self, a, td):
        ext = a.tables[TYPEDEF][td - 1][3]
        t = a.coded_type(ext)
        if t is not None and t[0] == "G":
            t = t[1]
        return t

    def chain(self, a, td):
        """Base type names from the nearest up, as CLR names. Ends with '?name' if unresolved."""
        out = []
        cur = (a, td)
        for _ in range(40):
            t = self.base_of(*cur)
            if t is None:
                break
            if t[0] == "P":
                out.append(PRIM_CLR.get(t[1], t[1]))
                break
            if t[0] != "T":
                break
            out.append(t[1])
            nxt = self.resolve(t[1], t[2])
            if nxt is None:
                out[-1] = "?" + t[1]
                break
            cur = nxt
        return out

    def is_public(self, t):
        """True when C# code outside the game can write typeof() of this type."""
        if t[0] == "P":
            return True
        if t[0] == "T":
            r = self.type_info(t[1], t[2])
            if r is None:
                return True
            a, td = r
            while True:
                vis = a.tables[TYPEDEF][td - 1][0] & 7
                if vis not in (1, 2):
                    return False
                parent = a.nested_parent.get(td)
                if not parent:
                    return True
                td = parent
        if t[0] == "G":
            return self.is_public(t[1]) and all(self.is_public(x) for x in t[2])
        if t[0] in ("&", "*", "[]", "[,]"):
            return self.is_public(t[1])
        if t[0] == "mod":
            return self.is_public(t[3])
        return False

    def enum_values(self, t):
        """{value: name} of an enum type, or None."""
        if t[0] != "T":
            return None
        key = (t[1], t[2])
        if key in self._enum_cache:
            return self._enum_cache[key]
        res = None
        r = self.type_info(t[1], t[2])
        if r:
            a, td = r
            base = self.base_of(a, td)
            if base and base[0] == "T" and base[1] == "System.Enum":
                res = {}
                for f in a.type_fields(td):
                    flags = a.tables[FIELD][f - 1][0]
                    if flags & 0x40:
                        c = a.constants.get((FIELD, f))
                        if c:
                            v, _ = decode_constant(c[0], a.blob(c[1]))
                            res.setdefault(v, a.string(a.tables[FIELD][f - 1][1]))
        self._enum_cache[key] = res
        return res

    def ambiguous(self, full):
        """The assembly name to qualify a type with when two assemblies define the same full name."""
        if self._ambiguous is None:
            seen = {}
            for key in sorted(self.paths):
                a = self.get(key)
                if a is None:
                    continue
                for td in range(1, len(a.tables[TYPEDEF]) + 1):
                    seen.setdefault(a.typedef_fullname(td), set()).add(a.name)
            self._ambiguous = {k: v for k, v in seen.items() if len(v) > 1}
        return full in self._ambiguous

    def assembly_of(self, t):
        r = self.type_info(t[1], t[2])
        return r[0].name if r else t[2]

    def enum_is_flags(self, t):
        r = self.type_info(t[1], t[2]) if t[0] == "T" else None
        if not r:
            return False
        a, td = r
        return "System.FlagsAttribute" in a.attribute_names((TYPEDEF, td))


def walk_types(t, out):
    k = t[0]
    if k == "T":
        out.add(t[1])
    elif k == "G":
        walk_types(t[1], out)
        for x in t[2]:
            walk_types(x, out)
    elif k in ("&", "*", "[]", "[,]"):
        walk_types(t[1], out)
    elif k == "mod":
        walk_types(t[3], out)


def has_modreq(t, name):
    while t and t[0] == "mod":
        if t[1] and t[2][0] == "T" and t[2][1] == name:
            return True
        t = t[3]
    return False


def has_generic_param(t):
    k = t[0]
    if k in ("V", "M"):
        return True
    if k == "G":
        return has_generic_param(t[1]) or any(has_generic_param(x) for x in t[2])
    if k in ("&", "*", "[]", "[,]"):
        return has_generic_param(t[1])
    if k == "mod":
        return has_generic_param(t[3])
    return False


def converter_shape(name):
    """Parts of a converter-generated name that the original compiler name also contains.

    CG_Outer_g__Local_5_0 and the original <Outer>g__Local|5_0 both contain "Outer" and "g__Local".
    """
    m = re.match(r"^CG_(\w*?)_([a-z]__\w+?)(?:_\d+_\d+)?$", name)
    if not m:
        return [name[3:]] if name.startswith("CG_") else [name]
    return [p for p in (m.group(2), m.group(1)) if p]


UNSTABLE_NOTE = ("patch target uses an exact compiler-generated name: RETUBED's build has two of this shape,"
                 " so the name may change between releases")


def plain_typeof(e):
    """True when the expression is one typeof(...) and nothing else, as attribute arguments require."""
    return bool(e) and e.startswith("typeof(") and e.endswith(")") and "AccessTools" not in e and ".Make" not in e


def unmod(t):
    while t and t[0] == "mod":
        t = t[3]
    return t


class Namer:
    """Formats type tuples as C#, as doc ID text, and as Type expressions for Harmony."""

    def __init__(self, resolver):
        self.resolver = resolver

    def _split_generic(self, full, args, fmt_part):
        parts = full.split("+")
        i = 0
        out = []
        for part in parts:
            n = arity(part)
            base = fmt_part(strip_arity(part))
            if n and args is not None:
                out.append(base + "<" + ", ".join(args[i:i + n]) + ">")
                i += n
            elif n:
                out.append(base + "<" + "," * (n - 1) + ">")
            else:
                out.append(base)
        return out

    def cs(self, t, tg=(), mg=(), full=False):
        k = t[0]
        if k == "P":
            return t[1]
        if k == "T":
            return self._cs_named(t[1], None, full)
        if k == "G":
            base = t[1]
            args = [self.cs(x, tg, mg, full) for x in t[2]]
            if base[0] == "T":
                if base[1] == "System.Nullable`1":
                    return args[0] + "?"
                if base[1].startswith("System.ValueTuple`") and 2 <= len(args) <= 7:
                    return "(" + ", ".join(args) + ")"
                return self._cs_named(base[1], args, full)
            return self.cs(base, tg, mg, full)
        if k == "V":
            return tg[t[1]] if t[1] < len(tg) else "T%d" % t[1]
        if k == "M":
            return mg[t[1]] if t[1] < len(mg) else "TM%d" % t[1]
        if k == "&":
            return "ref " + self.cs(t[1], tg, mg, full)
        if k == "*":
            return self.cs(t[1], tg, mg, full) + "*"
        if k == "[]":
            return self.cs(t[1], tg, mg, full) + "[]"
        if k == "[,]":
            return self.cs(t[1], tg, mg, full) + "[" + "," * (t[2] - 1) + "]"
        if k == "mod":
            return self.cs(t[3], tg, mg, full)
        return "?"

    def _cs_named(self, full, args, full_ns):
        ns = full.split("+")[0].rpartition(".")[0]
        rest = full[len(ns) + 1:] if ns else full
        parts = self._split_generic(rest, args, lambda s: s)
        name = ".".join(parts)
        return (ns + "." + name) if (full_ns and ns) else name

    def docid(self, t):
        k = t[0]
        if k == "P":
            return PRIM_CLR.get(t[1], t[1])
        if k == "T":
            return t[1].replace("+", ".")
        if k == "G":
            base = t[1]
            args = [self.docid(x) for x in t[2]]
            if base[0] != "T":
                return self.docid(base)
            parts = base[1].split("+")
            i = 0
            out = []
            for part in parts:
                n = arity(part)
                if n:
                    out.append(strip_arity(part) + "{" + ",".join(args[i:i + n]) + "}")
                    i += n
                else:
                    out.append(part)
            return ".".join(out)
        if k == "V":
            return "`%d" % t[1]
        if k == "M":
            return "``%d" % t[1]
        if k == "&":
            return self.docid(t[1]) + "@"
        if k == "*":
            return self.docid(t[1]) + "*"
        if k == "[]":
            return self.docid(t[1]) + "[]"
        if k == "[,]":
            return self.docid(t[1]) + "[" + ",".join(["0:"] * t[2]) + "]"
        if k == "mod":
            return self.docid(t[3])
        return "?"

    def _by_name(self, t):
        """AccessTools.TypeByName, qualified with the assembly when the name is not unique."""
        name = t[1]
        if self.resolver.ambiguous(name):
            name += ", " + self.resolver.assembly_of(t)
        return 'AccessTools.TypeByName("%s")' % name

    def _any_generated(self, t):
        names = set()
        walk_types(t, names)
        return any(ORIG.is_generated_type_name(n) for n in names)

    def _any_ambiguous(self, t):
        names = set()
        walk_types(t, names)
        return any(self.resolver.ambiguous(n) for n in names)

    def type_expr(self, t):
        """A C# expression that yields this System.Type, or None when it cannot be written."""
        k = t[0]
        if k == "P":
            if t[1] in ("void", "TypedReference", "delegate*"):
                return "typeof(%s)" % t[1] if t[1] == "void" else None
            return "typeof(%s)" % t[1]
        if self._any_generated(t):
            # Compiler-generated types have a name RETUBED's converter made. Patch targets never name
            # them: the caller matches them by shape instead.
            return None
        if k in ("T", "G", "[]", "[,]") and self.resolver.is_public(t) and not has_generic_param(t) \
                and not self._any_ambiguous(t):
            return "typeof(%s)" % self.cs(t, full=True)
        if k == "T":
            return self._by_name(t)
        if k == "G":
            base = t[1]
            if base[0] != "T":
                return None
            args = [self.type_expr(x) for x in t[2]]
            if any(a is None for a in args):
                return None
            if self.resolver.is_public(base) and not self.resolver.ambiguous(base[1]):
                b = "typeof(%s)" % self._cs_named(base[1], None, True)
            else:
                b = self._by_name(base)
            return b + ".MakeGenericType(" + ", ".join(args) + ")"
        if k in ("&", "*", "[]", "[,]"):
            inner = self.type_expr(t[1])
            if inner is None:
                return None
            if k == "&":
                return inner + ".MakeByRefType()"
            if k == "*":
                return inner + ".MakePointerType()"
            if k == "[]":
                return inner + ".MakeArrayType()"
            return inner + ".MakeArrayType(%d)" % t[2]
        if k == "mod":
            return self.type_expr(t[3])
        return None


class Builder:
    """Builds records for the types of one assembly."""

    def __init__(self, resolver, include_generated=False, original=None):
        self.r = resolver
        self.n = Namer(resolver)
        self.include_generated = include_generated
        self.original = original
        self._asm_known = False
        self.stats = {"types": 0, "members": 0, "generated_types_folded": 0,
                      "generated_members_folded": 0,
                      "retubed": {"types_added": 0, "types_renamed": 0, "members_added": 0, "converter_names": 0,
                                  "by_original": 0, "by_name": 0}}

    # ---- RETUBED labels -----------------------------------------------------

    def type_label(self, asm, clr):
        """A label when RETUBED added this type or its converter named it, else None."""
        parts = clr.split("+")
        if any(p.rpartition(".")[2].startswith("CG_") for p in parts):
            # A name RETUBED's converter made. Names spelled <...> are the compiler's own: no label.
            last = parts[-1].rpartition(".")[2]
            if not last.startswith("CG_"):
                return {"kind": "renamed", "what": "type nested in a compiler-generated type"}
            what = ORIG.describe_converter_name(last)[0].replace("member", "type")
            label = {"kind": "renamed", "what": what}
            if self.original is not None:
                orig_parts = []
                for part in parts:
                    head, dot, simple = part.rpartition(".")
                    if simple.startswith("CG_"):
                        simple = self.original.generated.get(simple)
                        if simple is None:
                            orig_parts = None
                            break
                    orig_parts.append(head + dot + simple)
                if orig_parts:
                    label["original"] = "+".join(orig_parts)
            return label
        if self._asm_known:
            if self.original.type_members(asm, clr) is None:
                return {"kind": "added", "by": "original", "named": ORIG.rule_type(asm, clr)}
            return None
        if ORIG.rule_type(asm, clr):
            return {"kind": "added", "by": "name"}
        return None

    def member_label(self, rec, kind, name):
        if rec.get("retubed"):
            return dict(rec["retubed"], inherited=True)
        if ORIG.is_converter_name(name):
            what, outer, _o = ORIG.describe_converter_name(name)
            label = {"kind": "renamed", "what": what}
            if outer:
                label["outer"] = outer
            if self.original is not None and name in self.original.generated:
                label["original"] = self.original.generated[name]
            return label
        orig = rec.get("_orig")
        if orig is not None:
            group = {"ctor": "method", "value": "field"}.get(kind, kind)
            if name not in orig.get(group, ()):
                return {"kind": "added", "by": "original", "named": ORIG.rule_member(name)}
            return None
        if not self._asm_known and ORIG.rule_member(name):
            return {"kind": "added", "by": "name"}
        return None

    # ---- helpers ------------------------------------------------------------

    def attrs(self, a, parent):
        return a.attributes(parent)

    def attr_text(self, full, fixed, named):
        short = full.rsplit(".", 1)[-1].split("+")[-1]
        if short.endswith("Attribute"):
            short = short[:-9]
        args = []
        if fixed:
            args += [self.value_text(v) for v in fixed]
        if named:
            args += ["%s = %s" % (k, self.value_text(v)) for k, v in named.items()]
        return short + ("(" + ", ".join(args) + ")" if args else "")

    def value_text(self, v):
        if isinstance(v, TypeName):
            name = v.split(",")[0].strip()
            return "typeof(%s)" % strip_arity(name.rsplit(".", 1)[-1].replace("+", "."))
        if isinstance(v, str):
            return cs_string(v) if len(v) != 1 else cs_string(v)
        if isinstance(v, bool):
            return "true" if v else "false"
        if v is None:
            return "null"
        if isinstance(v, list):
            return "{ " + ", ".join(self.value_text(x) for x in v) + " }"
        if isinstance(v, float):
            return repr(v)
        return str(v)

    def generic_names(self, a, owner):
        return [g[2] for g in a.generic_params.get(owner, [])]

    def generic_decl(self, a, owner, own_from, tg, mg):
        gps = a.generic_params.get(owner, [])[own_from:]
        if not gps:
            return "", ""
        names = []
        wheres = []
        for num, flags, name, row in gps:
            var = flags & 3
            names.append(("out " if var == 1 else "in " if var == 2 else "") + name)
            cons = []
            if flags & 0x04:
                cons.append("class")
            if flags & 0x08:
                cons.append("struct")
            for c in a.gp_constraints.get(row, []):
                ct = a.coded_type(c)
                if ct is None:
                    continue
                if flags & 0x08 and ct[0] == "T" and ct[1] == "System.ValueType":
                    continue
                cons.append(self.n.cs(ct, tg, mg))
            if flags & 0x10 and not flags & 0x08:
                cons.append("new()")
            if cons:
                wheres.append("where %s : %s" % (name, ", ".join(cons)))
        return "<" + ", ".join(names) + ">", (" " + " ".join(wheres)) if wheres else ""

    # ---- types --------------------------------------------------------------

    def type_display_name(self, a, td, tg):
        full = a.typedef_fullname(td)
        ns = self.namespace_of(a, td)
        rest = full[len(ns) + 1:] if ns else full
        parts = rest.split("+")
        out = []
        i = 0
        for p in parts:
            n = arity(p)
            out.append(strip_arity(p) + ("<" + ", ".join(tg[i:i + n]) + ">" if n else ""))
            i += n
        return ".".join(out)

    def namespace_of(self, a, td):
        while td in a.nested_parent:
            td = a.nested_parent[td]
        return a.string(a.tables[TYPEDEF][td - 1][2])

    def is_generated_type(self, a, td):
        name = a.string(a.tables[TYPEDEF][td - 1][1])
        if name == "<Module>":
            return True
        if is_generated_name(name) or ORIG.is_converter_name(name):
            return True
        names = a.attribute_names((TYPEDEF, td))
        if "Microsoft.CodeAnalysis.EmbeddedAttribute" in names:
            return True
        if any(n.endswith("CompilerGeneratedAttribute") for n in names):
            return True
        parent = a.nested_parent.get(td)
        return bool(parent) and self.is_generated_type(a, parent)

    def build_assembly(self, a, file_label):
        a.build_indexes()
        self.r.add(a)
        self._asm_known = self.original is not None and self.original.knows_assembly(a.name)
        types = []
        for td in range(1, len(a.tables[TYPEDEF]) + 1):
            if a.string(a.tables[TYPEDEF][td - 1][1]) == "<Module>":
                continue
            gen = self.is_generated_type(a, td)
            if gen and not self.include_generated:
                self.stats["generated_types_folded"] += 1
                continue
            types.append(self.build_type(a, td, file_label, gen))
        return types

    def build_type(self, a, td, file_label, generated):
        flags, name_i, ns_i, extends, _fl, _ml = a.tables[TYPEDEF][td - 1]
        clr = a.typedef_fullname(td)
        ns = self.namespace_of(a, td)
        tg = self.generic_names(a, (TYPEDEF, td))
        parent = a.nested_parent.get(td)
        parent_count = len(a.generic_params.get((TYPEDEF, parent), [])) if parent else 0
        display = self.type_display_name(a, td, tg)
        base = a.coded_type(extends)
        base_name = (base[1][1] if base[0] == "G" else base[1]) if base and base[0] in ("T", "G") else None
        if base and base[0] == "P":
            base_name = PRIM_CLR.get(base[1])
        if flags & 0x20:
            kind = "interface"
        elif base_name == "System.Enum":
            kind = "enum"
        elif base_name == "System.ValueType" and clr != "System.Enum":
            kind = "struct"
        elif base_name == "System.MulticastDelegate":
            kind = "delegate"
        else:
            kind = "class"
        access = TYPE_ACCESS[flags & 7]
        attrs_raw = a.attributes((TYPEDEF, td))
        attr_names = {x[0] for x in attrs_raw}
        shown_attrs = []
        if flags & 0x2000 and kind not in ("enum", "delegate"):
            shown_attrs.append("Serializable")
        for full, fixed, named in attrs_raw:
            if full in NOISE_ATTRS:
                continue
            shown_attrs.append(self.attr_text(full, fixed, named))
        chain = self.r.chain(a, td) if kind == "class" else []
        unity = None
        for c in chain:
            u = UNITY_KINDS.get(c.lstrip("?"))
            if u:
                unity = u
                break
        ifaces = [a.coded_type(i) for i in a.interfaces.get(td, [])]
        ifaces = [i for i in ifaces if i is not None]
        used = set()
        if base:
            walk_types(base, used)
        for i in ifaces:
            walk_types(i, used)
        rec = {
            "asm": a.name, "ns": ns, "clr": clr, "name": display, "kind": kind,
            "access": access, "id": "T:" + clr.replace("+", "."),
            "parent": a.typedef_fullname(parent) if parent else None,
            "unity": unity, "chain": chain, "attrs": shown_attrs, "flags": [],
            "file": file_label, "members": [], "nested": [], "refs": used,
        }
        label = self.type_label(a.name, clr)
        if label:
            rec["retubed"] = label
            if label["kind"] == "renamed":
                rec["flags"].append("retubed-name")
                self.stats["retubed"]["types_renamed"] += 1
            else:
                rec["flags"].append("retubed")
                self.stats["retubed"]["types_added"] += 1
                self.stats["retubed"]["by_" + label["by"]] += 1
        elif self._asm_known:
            rec["_orig"] = self.original.type_members(a.name, clr)
        if generated:
            rec["flags"].append("generated")
        if parent:
            rec["flags"].append("nested")
        if tg[parent_count:]:
            rec["flags"].append("generic")
        gdecl, gwhere = self.generic_decl(a, (TYPEDEF, td), parent_count, tg, ())
        for row in a.generic_params.get((TYPEDEF, td), [])[parent_count:]:
            for c in a.gp_constraints.get(row[3], []):
                ct = a.coded_type(c)
                if ct:
                    walk_types(ct, used)
        simple = strip_arity(a.string(name_i))
        mods = [access]
        if kind == "class":
            if flags & 0x80 and flags & 0x100:
                mods.append("static")
            elif flags & 0x80:
                mods.append("abstract")
            elif flags & 0x100:
                mods.append("sealed")
        if kind == "struct":
            if "System.Runtime.CompilerServices.IsReadOnlyAttribute" in attr_names:
                mods.append("readonly")
            if "System.Runtime.CompilerServices.IsByRefLikeAttribute" in attr_names:
                mods.append("ref")
        if kind == "delegate":
            decl = self.delegate_decl(a, td, mods, simple + gdecl, tg) + gwhere + ";"
            rec["decl"] = decl
            invoke = None
            for m in a.type_methods(td):
                if a.string(a.tables[METHOD][m - 1][3]) == "Invoke":
                    invoke = m
            if invoke:
                cc, gc, ret, params = SigReader(a, a.blob(a.tables[METHOD][invoke - 1][4])).method_sig()
                walk_types(ret, used)
                for p in params:
                    walk_types(p, used)
            self.stats["types"] += 1
            return rec
        heads = []
        if kind == "enum":
            under = "int"
            for f in a.type_fields(td):
                if a.string(a.tables[FIELD][f - 1][1]) == "value__":
                    t = SigReader(a, a.blob(a.tables[FIELD][f - 1][2])).field_sig()
                    under = self.n.cs(t)
            rec["underlying"] = under
            if under != "int":
                heads.append(under)
            if "System.FlagsAttribute" in attr_names:
                rec["flags"].append("flags")
        else:
            if base and kind == "class" and base_name != "System.Object":
                heads.append(self.n.cs(base, tg))
            heads += [self.n.cs(i, tg) for i in ifaces]
        decl = " ".join(mods) + " " + kind + " " + simple + gdecl
        if heads:
            decl += " : " + ", ".join(heads)
        decl += gwhere
        rec["decl"] = decl
        rec["nested_rows"] = a.nested_children.get(td, [])
        self.build_members(a, td, rec, tg, kind)
        self.stats["types"] += 1
        return rec

    def delegate_decl(self, a, td, mods, name, tg):
        for m in a.type_methods(td):
            if a.string(a.tables[METHOD][m - 1][3]) == "Invoke":
                ret, params, _ = self.method_parts(a, m, tg, ())
                return " ".join(mods) + " delegate " + ret + " " + name + "(" + ", ".join(params) + ")"
        return " ".join(mods) + " delegate void " + name + "()"

    # ---- members ------------------------------------------------------------

    def param_list(self, a, m, ptypes, tg, mg, is_ext=False):
        rows = {}
        for p in a.method_params(m):
            pf, seq, pname = a.tables[PARAM][p - 1]
            rows[seq] = (p, pf, a.string(pname))
        out = []
        harmony = []
        for i, t in enumerate(ptypes, 1):
            p, pf, pname = rows.get(i, (0, 0, ""))
            if not pname:
                pname = "arg%d" % (i - 1)
            pattrs = a.attribute_names((PARAM, p)) if p else []
            prefix = ""
            core = unmod(t)
            arg_kind = "Normal"
            if core[0] == "&":
                if pf & 2 and not pf & 1:
                    prefix = "out "
                    arg_kind = "Out"
                elif "System.Runtime.CompilerServices.IsReadOnlyAttribute" in pattrs or \
                        has_modreq(core[1], "System.Runtime.InteropServices.InAttribute") or \
                        has_modreq(t, "System.Runtime.InteropServices.InAttribute"):
                    prefix = "in "
                    arg_kind = "Ref"
                else:
                    prefix = "ref "
                    arg_kind = "Ref"
                text_t = self.n.cs(core[1], tg, mg)
            else:
                text_t = self.n.cs(t, tg, mg)
                if core[0] == "*":
                    arg_kind = "Pointer"
            if "System.ParamArrayAttribute" in pattrs:
                prefix = "params " + prefix
            if is_ext and i == 1:
                prefix = "this " + prefix
            s = prefix + text_t + " " + pname
            if pf & 0x1000 and p:
                c = a.constants.get((PARAM, p))
                if c:
                    s += " = " + self.default_text(c, core, tg, mg)
            elif pf & 0x10:
                s += " /* optional */"
            out.append(s)
            harmony.append((core, arg_kind))
        return out, harmony

    def default_text(self, c, t, tg, mg):
        etype, blob = c
        v, lit = decode_constant(etype, md_blob(self._cur, blob))
        if etype == 0x12:
            if t[0] in ("V", "M"):
                return "default"
            if t[0] == "T":
                info = self.r.type_info(t[1], t[2])
                if info:
                    base = self.r.base_of(*info)
                    if base and base[0] == "T" and base[1] == "System.ValueType":
                        return "default"
            return "null"
        ev = self.r.enum_values(t) if t[0] == "T" else None
        if ev is not None:
            tn = self.n.cs(t, tg, mg)
            if v in ev:
                return tn + "." + ev[v]
            if isinstance(v, int) and v > 0 and self.r.enum_is_flags(t):
                bits = [(k, n) for k, n in ev.items() if isinstance(k, int) and k > 0 and k & (k - 1) == 0]
                parts = [n for k, n in sorted(bits) if v & k]
                if parts and sum(k for k, n in bits if v & k) == v:
                    return " | ".join(tn + "." + n for n in parts)
            return "(%s)%s" % (tn, lit)
        return lit

    def method_parts(self, a, m, tg, mg):
        self._cur = a
        sig = SigReader(a, a.blob(a.tables[METHOD][m - 1][4])).method_sig()
        cc, gc, ret, params = sig
        is_ext = "System.Runtime.CompilerServices.ExtensionAttribute" in a.attribute_names((METHOD, m))
        plist, harmony = self.param_list(a, m, params, tg, mg, is_ext)
        r = unmod(ret)
        if r[0] == "&":
            rtext = ("ref readonly " if has_modreq(ret, "System.Runtime.InteropServices.InAttribute")
                     or has_modreq(r[1], "System.Runtime.InteropServices.InAttribute") else "ref ") + \
                self.n.cs(r[1], tg, mg)
        else:
            rtext = self.n.cs(ret, tg, mg)
        return rtext, plist, (sig, harmony)

    def build_members(self, a, td, rec, tg, kind):
        self._cur = a
        members = rec["members"]
        used = rec["refs"]
        clr = rec["clr"]
        did_type = clr.replace("+", ".")
        type_t = ("T", clr, a.name)
        own_generic = bool(tg)
        is_unity_obj = rec["unity"] is not None
        serializable_owner = is_unity_obj or "Serializable" in rec["attrs"]
        props = a.type_props.get(td, [])
        events = a.type_events.get(td, [])
        accessor_methods = set()
        event_names = set()
        backing = set()
        default_member = None
        for full, fixed, named in a.attributes((TYPEDEF, td)):
            if full == "System.Reflection.DefaultMemberAttribute" and fixed:
                default_member = fixed[0]
        for ev in events:
            event_names.add(a.string(a.tables[EVENT][ev - 1][1]))
        for p in props:
            for sem, mm in a.semantics_of_assoc.get((PROPERTY, p), []):
                accessor_methods.add(mm)
        for ev in events:
            for sem, mm in a.semantics_of_assoc.get((EVENT, ev), []):
                accessor_methods.add(mm)
        field_names = {}
        for f in a.type_fields(td):
            field_names[a.string(a.tables[FIELD][f - 1][1])] = f

        # Fields
        for f in a.type_fields(td):
            fflags, fname_i, fsig = a.tables[FIELD][f - 1]
            fname = a.string(fname_i)
            if kind == "enum":
                if fname == "value__":
                    continue
                c = a.constants.get((FIELD, f))
                lit = decode_constant(c[0], a.blob(c[1]))[1] if c else "?"
                members.append(self.member(rec, "value", fname, "%s = %s" % (fname, lit),
                                           "F:%s.%s" % (did_type, fname), [], "public", True))
                continue
            gen = is_generated_name(fname) or ORIG.is_converter_name(fname)
            if gen:
                m_ = re.match(r"(?:<(.+)>|CG_(.+)_)k__BackingField$", fname)
                if m_:
                    backing.add(m_.group(1) or m_.group(2))
                if not self.include_generated:
                    self.stats["generated_members_folded"] += 1
                    continue
            if fname in event_names:
                backing.add("event:" + fname)
                if not self.include_generated:
                    continue
            t = SigReader(a, a.blob(fsig)).field_sig()
            walk_types(t, used)
            access = ACCESS[fflags & 7]
            mods = [access]
            flags = []
            if fflags & 0x40:
                mods.append("const")
                flags.append("const")
            else:
                if fflags & 0x10:
                    mods.append("static")
                    flags.append("static")
                if fflags & 0x20:
                    mods.append("readonly")
                    flags.append("readonly")
                if has_modreq(t, "System.Runtime.CompilerServices.IsVolatile"):
                    mods.append("volatile")
            text = " ".join(mods) + " " + self.n.cs(t, tg) + " " + fname
            if fflags & 0x40:
                c = a.constants.get((FIELD, f))
                if c:
                    text += " = " + self.default_text(c, unmod(t), tg, ())
            notes = []
            fattrs = {}
            for full, fixed, named in a.attributes((FIELD, f)):
                if full in FIELD_ATTRS:
                    fattrs[FIELD_ATTRS[full]] = fixed
            if fflags & 0x80:
                notes.append("NonSerialized")
            for k in ("SerializeField", "SerializeReference", "HideInInspector", "OdinSerialize", "Obsolete"):
                if k in fattrs:
                    notes.append(k)
            if "FormerlySerializedAs" in fattrs and fattrs["FormerlySerializedAs"]:
                notes.append("FormerlySerializedAs(%s)" % cs_string(str(fattrs["FormerlySerializedAs"][0])))
            if serializable_owner and not fflags & (0x10 | 0x20 | 0x40 | 0x80) and \
                    (fflags & 7 == 6 or "SerializeField" in fattrs or "SerializeReference" in fattrs):
                flags.append("serialized")
            if gen:
                flags.append("generated")
            rec_m = self.member(rec, "field", fname, text + ";", "F:%s.%s" % (did_type, fname),
                                flags, access, bool(fflags & 0x10 or fflags & 0x40))
            if notes:
                rec_m["notes"] = notes
            if self.is_singleton(fname, t, type_t, fflags & 0x10):
                rec_m["flags"].append("singleton")
            members.append(rec_m)

        # Properties
        for p in props:
            pflags, pname_i, psig = a.tables[PROPERTY][p - 1]
            pname = a.string(pname_i)
            cc, t, ptypes = SigReader(a, a.blob(psig)).property_sig()
            walk_types(t, used)
            for x in ptypes:
                walk_types(x, used)
            acc = {}
            for sem, mm in a.semantics_of_assoc.get((PROPERTY, p), []):
                if sem & 2:
                    acc["get"] = mm
                elif sem & 1:
                    acc["set"] = mm
            if not acc:
                continue
            accessors = []
            best = None
            for k in ("get", "set"):
                if k in acc:
                    mf = a.tables[METHOD][acc[k] - 1][2]
                    if best is None or ACCESS_RANK[ACCESS[mf & 7]] > ACCESS_RANK[ACCESS[best & 7]]:
                        best = mf
            paccess = ACCESS[best & 7]
            flags = []
            mods = [paccess] if "." not in pname and not (kind == "interface" and paccess == "public") else []
            mods += self.method_modifiers(a, acc.get("get") or acc.get("set"), kind, flags)
            setter_init = False
            for k in ("get", "set"):
                if k not in acc:
                    continue
                mf = a.tables[METHOD][acc[k] - 1][2]
                aa = ACCESS[mf & 7]
                word = k
                if k == "set":
                    sret = SigReader(a, a.blob(a.tables[METHOD][acc[k] - 1][4])).method_sig()[2]
                    if has_modreq(sret, "System.Runtime.CompilerServices.IsExternalInit"):
                        word = "init"
                        setter_init = True
                accessors.append((aa + " " if aa != paccess and "." not in pname else "") + word + ";")
            if pname in backing:
                flags.append("auto")
            ptext = self.n.cs(unmod(t), tg) if unmod(t)[0] != "&" else "ref " + self.n.cs(unmod(t)[1], tg)
            if ptypes:
                plist, _h = self.param_list(a, acc.get("get") or acc.get("set"),
                                            ptypes, tg, ())
                head = "this[" + ", ".join(plist) + "]" if pname == (default_member or "Item") else \
                    pname + "[" + ", ".join(plist) + "]"
                flags.append("indexer")
            else:
                head = pname
            if "." in pname:
                flags.append("explicit-impl")
            text = " ".join(mods + [ptext, head]) + " { " + " ".join(accessors) + " }"
            if setter_init:
                flags.append("init")
            idp = "P:%s.%s" % (did_type, pname.replace(".", "#"))
            if ptypes:
                idp += "(" + ",".join(self.n.docid(x) for x in ptypes) + ")"
            static = "static" in mods
            rec_m = self.member(rec, "property", pname, text, idp, flags, paccess, static)
            patch = {}
            for k in ("get", "set"):
                if k in acc:
                    patch[k] = self.patch_accessor(a, acc[k], type_t, pname, k, ptypes, own_generic, tg)
            rec_m["patch"] = patch
            if self.is_singleton(pname, t, type_t, static):
                rec_m["flags"].append("singleton")
            members.append(rec_m)

        # Events
        for ev in events:
            eflags, ename_i, etype = a.tables[EVENT][ev - 1]
            ename = a.string(ename_i)
            t = a.coded_type(etype)
            if t:
                walk_types(t, used)
            acc = {}
            for sem, mm in a.semantics_of_assoc.get((EVENT, ev), []):
                if sem & 8:
                    acc["add"] = mm
                elif sem & 0x10:
                    acc["remove"] = mm
            any_m = acc.get("add") or acc.get("remove")
            if not any_m:
                continue
            mf = a.tables[METHOD][any_m - 1][2]
            access = ACCESS[mf & 7]
            flags = []
            mods = ([access] if "." not in ename and not (kind == "interface" and access == "public") else []) + \
                self.method_modifiers(a, any_m, kind, flags)
            if "event:" + ename in backing:
                flags.append("field-like")
            text = " ".join(mods + ["event", self.n.cs(t, tg) if t else "?", ename]) + ";"
            rec_m = self.member(rec, "event", ename, text, "E:%s.%s" % (did_type, ename.replace(".", "#")),
                                flags, access, "static" in mods)
            rec_m["patch"] = {k: self.patch_method_by_name(a, acc[k], type_t, k + "_" + ename, own_generic)
                              for k in acc}
            members.append(rec_m)

        # Methods and constructors
        # Names that also have a generic overload: GetMethod with parameter types finds both.
        generic_names = set()
        all_method_names = [a.string(a.tables[METHOD][m - 1][3]) for m in a.type_methods(td)]
        for m in a.type_methods(td):
            if a.blob(a.tables[METHOD][m - 1][4])[0] & 0x10:
                generic_names.add(a.string(a.tables[METHOD][m - 1][3]))
        for m in a.type_methods(td):
            if m in accessor_methods:
                continue
            rva, iflags, mflags, mname_i, msig, _pl = a.tables[METHOD][m - 1]
            mname = a.string(mname_i)
            gen = (is_generated_name(mname) or (ORIG.is_converter_name(mname) and "_g__" not in mname)) \
                and mname not in (".ctor", ".cctor")
            if gen and not self.include_generated:
                self.stats["generated_members_folded"] += 1
                continue
            mg = self.generic_names(a, (METHOD, m))
            ret, plist, (sig, harmony) = self.method_parts(a, m, tg, mg)
            cc, gc, rett, ptypes = sig
            walk_types(rett, used)
            for x in ptypes:
                walk_types(x, used)
            access = ACCESS[mflags & 7]
            flags = []
            mods = self.method_modifiers(a, m, kind, flags)
            explicit = "." in mname and mname not in (".ctor", ".cctor")
            if explicit:
                flags.append("explicit-impl")
            gdecl, gwhere = self.generic_decl(a, (METHOD, m), 0, tg, mg)
            if gc:
                flags.append("generic")
            if own_generic:
                flags.append("generic-type")
            body_type = None
            for full, fixed, named in a.attributes((METHOD, m)):
                if full in ASYNC_ATTRS:
                    flags.append(ASYNC_ATTRS[full])
                    if fixed and fixed[0]:
                        body_type = str(fixed[0]).split(",")[0].strip()
                elif full == "System.ObsoleteAttribute":
                    flags.append("obsolete")
            if "async" in flags and "async" not in mods:
                mods.append("async")
            if "System.Runtime.CompilerServices.ExtensionAttribute" in a.attribute_names((METHOD, m)):
                flags.append("extension")
            pstr = "(" + ", ".join(plist) + ")"
            idm_params = "(" + ",".join(self.n.docid(x) for x in ptypes) + ")" if ptypes else ""
            if mname == ".ctor":
                kindm = "ctor"
                text = " ".join([access] + [x for x in mods if x not in ("async",)]) + " " + \
                    strip_arity(rec["clr"].rsplit("+", 1)[-1].rsplit(".", 1)[-1]) + pstr + ";"
                idm = "M:%s.#ctor%s" % (did_type, idm_params)
            elif mname == ".cctor":
                kindm = "ctor"
                flags.append("static-ctor")
                text = "static " + strip_arity(rec["clr"].rsplit("+", 1)[-1].rsplit(".", 1)[-1]) + "();"
                idm = "M:%s.#cctor" % did_type
            else:
                kindm = "method"
                lead = ([access] if not explicit and not (kind == "interface" and access == "public")
                        else ([] if explicit else []))
                if mflags & 0x800 and mname in OPERATORS:
                    flags.append("operator")
                    text = " ".join(lead + mods) + " %s operator %s%s;" % (ret, OPERATORS[mname], pstr)
                elif mflags & 0x800 and mname in ("op_Implicit", "op_Explicit"):
                    flags.append("operator")
                    flags.append("conversion")
                    text = " ".join(lead + mods) + " %s operator %s%s;" % (
                        "implicit" if mname == "op_Implicit" else "explicit", ret, pstr)
                elif mname == "Finalize" and not ptypes and kind == "class" and "override" in mods:
                    text = "~" + strip_arity(rec["clr"].rsplit("+", 1)[-1].rsplit(".", 1)[-1]) + "();"
                    flags.append("finalizer")
                else:
                    text = " ".join(lead + mods + [ret, mname + gdecl + pstr]) + gwhere + ";"
                idm = "M:%s.%s%s%s" % (did_type, mname.replace(".", "#"), "``%d" % gc if gc else "", idm_params)
                if mname in ("op_Implicit", "op_Explicit"):
                    idm += "~" + self.n.docid(rett)
                if rec["unity"] in ("MonoBehaviour", "ScriptableObject") and mname in UNITY_MESSAGES \
                        and not mflags & 0x10:
                    flags.append("unity-message")
            text = re.sub(r"\s+", " ", text).strip()
            if gen:
                flags.append("generated")
            rec_m = self.member(rec, kindm, mname, text, idm, flags, access, bool(mflags & 0x10))
            if body_type:
                rec_m["body"] = body_type.replace("/", "+")
            shape = None
            if ORIG.is_converter_name(mname) or "<" in mname:
                shape = self._name_shape(mname, all_method_names)
            self.unstable = False
            rec_m["patch"] = self.patch_method(a, m, mname, type_t, harmony, gc, own_generic, flags,
                                               body_type, mname in generic_names, rett, shape=shape)
            if self.unstable:
                rec_m.setdefault("notes", []).append(UNSTABLE_NOTE)
                flags.append("unstable-target")
                self.stats["unstable_targets"] = self.stats.get("unstable_targets", 0) + 1
            members.append(rec_m)

    def is_singleton(self, name, t, type_t, static):
        if not static:
            return False
        core = unmod(t)
        if core[0] == "T" and core[1] == type_t[1]:
            return True
        n = name.lstrip("_")
        if n.startswith("s_") or n.startswith("m_"):
            n = n[2:]
        return n.lower() == "instance"

    def member(self, rec, kind, name, decl, idv, flags, access, static):
        self.stats["members"] += 1
        m = {"k": kind, "name": name, "decl": decl, "id": idv, "flags": flags,
             "access": access, "static": bool(static)}
        label = self.member_label(rec, kind, name)
        if label:
            m["retubed"] = label
            if label["kind"] == "renamed":
                flags.append("retubed-name")
                if not label.get("inherited"):
                    self.stats["retubed"]["converter_names"] += 1
            else:
                flags.append("retubed")
                if not label.get("inherited"):
                    self.stats["retubed"]["members_added"] += 1
                    self.stats["retubed"]["by_" + label["by"]] += 1
        return m

    def method_modifiers(self, a, m, kind, flags):
        rva, iflags, mflags, _n, _s, _p = a.tables[METHOD][m - 1]
        mods = []
        if mflags & 0x10:
            mods.append("static")
            flags.append("static")
        if kind == "interface":
            if mflags & 0x400:
                flags.append("abstract")
            elif mflags & 0x40 and not mflags & 0x10:
                flags.append("virtual")
            return mods
        if mflags & 0x400:
            mods.append("abstract" if mflags & 0x100 else "abstract override")
            flags.append("abstract")
        elif mflags & 0x40:
            if mflags & 0x100:
                if not mflags & 0x20:
                    mods.append("virtual")
                    flags.append("virtual")
            else:
                mods.append("sealed override" if mflags & 0x20 else "override")
                flags.append("override")
        if mflags & 0x2000 or iflags & 0x1000 or (rva == 0 and not mflags & 0x400 and iflags & 3 == 0):
            mods.append("extern")
            flags.append("extern")
        return mods

    # ---- patch targets ------------------------------------------------------

    def _types_array(self, harmony):
        exprs = []
        kinds = []
        attr_ok = True
        for core, kind in harmony:
            # Attributes name the element type and say Ref, Out, or Pointer in ArgumentType.
            base = core[1] if core[0] in ("&", "*") else core
            e = self.n.type_expr(base)
            if e is None:
                return None, None, False
            if not plain_typeof(e):
                attr_ok = False
            exprs.append(e)
            kinds.append(kind)
        return exprs, kinds, attr_ok

    def _code_types_array(self, harmony):
        out = []
        for core, kind in harmony:
            e = self.n.type_expr(core)
            if e is None:
                return None
            out.append(e)
        return "new Type[] { " + ", ".join(out) + " }" if out else "Type.EmptyTypes"

    def patch_method(self, a, m, mname, type_t, harmony, gc, own_generic, flags, body_type, generic_sibling, rett,
                     shape=None):
        if "extern" in flags:
            return "cannot patch: extern method with no IL body"
        if "abstract" in flags:
            return "cannot patch: abstract, patch the overrides instead"
        type_e = self._type_expr_for(type_t) if not own_generic else None
        if type_e is None and not own_generic:
            return "cannot patch by a stable name: a top-level compiler-generated type"
        type_public = plain_typeof(type_e)
        if own_generic:
            open_t = 'AccessTools.TypeByName("%s")' % type_t[1]
            if ORIG.is_generated_type_name(type_t[1]):
                open_t = self._type_expr_for(type_t)
                if open_t is None:
                    return "cannot patch by a stable name: a top-level compiler-generated type"
            elif self.r.is_public(type_t):
                open_t = "typeof(%s)" % self.n._cs_named(type_t[1], None, True)
            if shape and mname not in (".ctor", ".cctor"):
                return ("TargetMethod: AccessTools.FirstMethod(%s.MakeGenericType(/* type arguments */), m => %s)"
                        " (generic type: patch a closed type)" % (
                            open_t, " && ".join("m.Name.Contains(%s)" % cs_string(x) for x in shape)))
            if mname in (".ctor", ".cctor"):
                return ("TargetMethod: AccessTools.Constructor(%s.MakeGenericType(/* type arguments */), "
                        "/* parameter types */ null%s) (generic type: patch a closed type)" % (
                            open_t, ", true" if mname == ".cctor" else ""))
            return ("TargetMethod: AccessTools.Method(%s.MakeGenericType(/* type arguments */), \"%s\")"
                    " (generic type: patch a closed type)" % (open_t, mname))
        if gc:
            return ("TargetMethod: AccessTools.Method(%s, \"%s\", %s, new Type[] { /* %d type arguments */ })"
                    " (generic method: patch a closed instance)" % (
                        type_e, mname, self._code_types_array(harmony) or "null", gc))
        if "conversion" in flags:
            ret_e = self.n.type_expr(rett) or "/* return type */ null"
            return ("TargetMethod: AccessTools.FirstMethod(%s, m => m.Name == \"%s\" && m.ReturnType == %s)"
                    % (type_e, mname, ret_e))
        if shape and mname not in (".ctor", ".cctor"):
            conds = ["m.Name.Contains(%s)" % cs_string(x) for x in shape]
            conds += self._param_conds(harmony, type_t, type_e)
            expr = "AccessTools.FirstMethod(%s, m => %s)" % (type_e, " && ".join(conds))
            return "TargetMethod: " + expr + self._movenext(flags, expr)
        if generic_sibling and mname not in (".ctor", ".cctor"):
            conds = ["m.Name == %s" % cs_string(mname), "!m.IsGenericMethodDefinition"]
            conds += self._param_conds(harmony, type_t, type_e)
            expr = "AccessTools.FirstMethod(%s, m => %s)" % (type_e, " && ".join(conds))
            return "TargetMethod: " + expr + self._movenext(flags, expr)
        exprs, kinds, attr_ok = self._types_array(harmony)
        if mname == ".cctor":
            if type_public:
                return "[HarmonyPatch(typeof(%s), MethodType.StaticConstructor)]" % type_e[7:-1]
            return "TargetMethod: AccessTools.Constructor(%s, null, true)" % type_e
        if exprs is not None and attr_ok and type_public:
            tarr = ("new Type[] { " + ", ".join(exprs) + " }") if exprs else "new Type[0]"
            varr = ""
            if any(k != "Normal" for k in kinds):
                varr = ", new ArgumentType[] { " + ", ".join("ArgumentType." + k for k in kinds) + " }"
            if mname == ".ctor":
                s = "[HarmonyPatch(typeof(%s), MethodType.Constructor, %s%s)]" % (type_e[7:-1], tarr, varr)
            else:
                s = "[HarmonyPatch(typeof(%s), %s, %s%s)]" % (type_e[7:-1], cs_string(mname), tarr, varr)
            expr = "AccessTools.Method(%s, %s, %s)" % (type_e, cs_string(mname), self._code_types_array(harmony))
            return s + self._movenext(flags, expr)
        arr = self._code_types_array(harmony)
        if arr is None:
            # A parameter type has a converter-made name: match the parameters by shape.
            conds = self._param_conds(harmony, type_t, type_e)
            if mname == ".ctor":
                return "TargetMethod: AccessTools.FirstConstructor(%s, m => !m.IsStatic && %s)" % (
                    type_e, " && ".join(conds))
            expr = "AccessTools.FirstMethod(%s, m => %s)" % (
                type_e, " && ".join(["m.Name == %s" % cs_string(mname)] + conds))
            return "TargetMethod: " + expr + self._movenext(flags, expr)
        if mname == ".ctor":
            return "TargetMethod: AccessTools.Constructor(%s, %s)" % (type_e, arr)
        expr = "AccessTools.Method(%s, %s, %s)" % (type_e, cs_string(mname), arr)
        return "TargetMethod: " + expr + self._movenext(flags, expr)

    def _name_shape(self, name, siblings):
        """Shape tokens for a compiler-generated name, unique among its siblings when the ordinal is needed."""
        original = name if "<" in name else (self.original.generated.get(name) if self.original is not None else None)
        shape = ORIG.shape_tokens(name, original)
        if shape and sum(1 for n in siblings if all(x in n for x in shape)) > 1:
            # Another member has the same shape: the compiler's ordinal tells them apart.
            shape = ORIG.shape_tokens(name, original, keep_numbers=True)
        return shape

    def _name_conds(self, var, name, siblings, exact=None):
        """C# conditions on var.Name that match both spellings of a compiler-generated name.

        When RETUBED's build has another member of the same shape, even with the compiler's ordinal,
        no shape tells them apart: then the exact name is used, and self.unstable is set.
        """
        shape = self._name_shape(name, siblings)
        if shape:
            matches = sum(1 for n in siblings if all(x in n for x in shape))
            conds = ["%s.Name.Contains(%s)" % (var, cs_string(x)) for x in shape]
        else:
            # Only one letter is left, as in <>c: it ends the name, after a character that is not a letter.
            last = strip_arity(name)[-1:]
            matches = sum(1 for n in siblings if n.endswith(last) and len(n) > 1 and not n[-2].isalnum())
            conds = ['%s.Name.EndsWith(%s)' % (var, cs_string(last)),
                     "!char.IsLetterOrDigit(%s.Name[%s.Name.Length - 2])" % (var, var)]
        if matches > 1:
            self.unstable = True
            return ["%s.Name == %s" % (var, cs_string(exact or name))]
        return conds

    def _sibling_types(self, parent_clr, scope):
        r = self.r.type_info(parent_clr, scope)
        if not r:
            return []
        a, td = r
        return [strip_arity(a.string(a.tables[TYPEDEF][c - 1][1])) for c in a.nested_children.get(td, [])]

    def _type_expr_for(self, type_t):
        """The declaring type as an expression. A compiler-generated type is found by shape inside its
        outer type, so the expression works with RETUBED's converter name and with the compiler's name."""
        if not ORIG.is_generated_type_name(type_t[1]):
            return self.n.type_expr(type_t)
        parent, _plus, simple = type_t[1].rpartition("+")
        if not parent:
            return None
        parent_e = self._type_expr_for(("T", parent, type_t[2]))
        if parent_e is None:
            return None
        conds = self._name_conds("t", strip_arity(simple), self._sibling_types(parent, type_t[2]), exact=simple)
        return "AccessTools.FirstInner(%s, t => %s)" % (parent_e, " && ".join(conds))

    def _param_conds(self, harmony, type_t, type_e):
        """C# conditions on m's parameters. Named types are compared exactly. Compiler-generated types,
        whose names RETUBED's converter made, are matched by shape: the parts both spellings of the name
        share, by-ref or not, and the type they are nested in."""
        if all(self.n.type_expr(core) is not None for core, _k in harmony):
            arr = self._code_types_array(harmony)
            return ["m.GetParameters().Select(p => p.ParameterType).SequenceEqual(%s)" % arr]
        conds = ["m.GetParameters().Length == %d" % len(harmony)]
        for i, (core, _kind) in enumerate(harmony):
            p = "m.GetParameters()[%d].ParameterType" % i
            e = self.n.type_expr(core)
            if e is not None:
                conds.append("%s == %s" % (p, e))
                continue
            t = unmod(core)
            while t[0] in ("&", "*", "[]", "[,]"):
                conds.append({"&": "%s.IsByRef", "*": "%s.IsPointer"}.get(t[0], "%s.IsArray") % p)
                p += ".GetElementType()"
                t = unmod(t[1])
            if t[0] == "G":
                conds.append("%s.IsGenericType" % p)
                t = t[1]
            if t[0] != "T":
                continue
            if not ORIG.is_generated_type_name(t[1]):
                conds.append("%s.FullName == %s" % (p, cs_string(t[1])))
                continue
            parent, _plus, simple = t[1].rpartition("+")
            # The method is already picked by its own name, so the parameter needs no ordinal.
            conds += self._name_conds(p, strip_arity(simple), [], exact=simple)
            if parent and parent == type_t[1] and type_e:
                conds.append("%s.DeclaringType == %s" % (p, type_e))
            elif parent and not ORIG.is_generated_type_name(parent):
                pe = self.n.type_expr(("T", parent, t[2]))
                if pe:
                    conds.append("%s.DeclaringType == %s" % (p, pe))
        return conds

    def _movenext(self, flags, method_expr):
        """The second target for the real body of an iterator or async method.

        Neither form names the generated state machine type, so it works whatever that type is called.
        """
        if "iterator" in flags:
            return " | MoveNext: TargetMethod: AccessTools.EnumeratorMoveNext(%s)" % method_expr
        if "async" in flags or "async-iterator" in flags:
            return (" | MoveNext: TargetMethod: AccessTools.Method(((System.Runtime.CompilerServices."
                    "StateMachineAttribute)Attribute.GetCustomAttribute(%s, typeof(System.Runtime."
                    "CompilerServices.StateMachineAttribute))).StateMachineType, \"MoveNext\")" % method_expr)
        return ""
    def patch_accessor(self, a, m, type_t, pname, k, ptypes, own_generic, tg):
        flags = []
        self.method_modifiers(a, m, "class", flags)
        if "extern" in flags:
            return "cannot patch: extern method with no IL body"
        if "abstract" in flags:
            return "cannot patch: abstract, patch the overrides instead"
        if own_generic:
            return self.patch_method(a, m, a.string(a.tables[METHOD][m - 1][3]), type_t, [], 0, True, flags,
                                     None, False, None)
        type_e = self._type_expr_for(type_t)
        if type_e is None:
            return "cannot patch by a stable name: a top-level compiler-generated type"
        mt = "Getter" if k == "get" else "Setter"
        if not ptypes and plain_typeof(type_e):
            return "[HarmonyPatch(typeof(%s), %s, MethodType.%s)]" % (type_e[7:-1], cs_string(pname), mt)
        if not ptypes:
            return "TargetMethod: AccessTools.Property%s(%s, %s)" % (mt, type_e, cs_string(pname))
        return self.patch_method_by_name(a, m, type_t, a.string(a.tables[METHOD][m - 1][3]), own_generic)

    def patch_method_by_name(self, a, m, type_t, name, own_generic):
        flags = []
        self.method_modifiers(a, m, "class", flags)
        sig = SigReader(a, a.blob(a.tables[METHOD][m - 1][4])).method_sig()
        harmony = [(unmod(t), "Normal") for t in sig[3]]
        return self.patch_method(a, m, name, type_t, harmony, 0, own_generic, flags, None, False, sig[2])


def md_blob(a, blob_index):
    return a.blob(blob_index)
