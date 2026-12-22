"""What a mod's DLL says of itself, read from its .NET metadata without loading it: the [BepInPlugin] and
[BepInDependency] attributes, the assembly's company (the author on the Mods page), description, configuration (a
release build says "Release"), the assemblies it references, and the types it defines and uses.

The reading is RETUBED's own reader (pe_meta.py, the one the Mods page uses), loaded from the RETUBED folder."""
import struct

from .common import ToolError

ASM_ATTRS = {"AssemblyCompanyAttribute": "company", "AssemblyDescriptionAttribute": "description",
             "AssemblyTitleAttribute": "title", "AssemblyInformationalVersionAttribute": "info_version",
             "AssemblyConfigurationAttribute": "configuration"}


def _cuint(b, p):
    x = b[p]
    if x & 0x80 == 0:
        return x, 1
    if x & 0xC0 == 0x80:
        return ((x & 0x3F) << 8) | b[p + 1], 2
    return ((x & 0x1F) << 24) | (b[p + 1] << 16) | (b[p + 2] << 8) | b[p + 3], 4


def _ser_string(b, p):
    if b[p] == 0xFF:
        return None, p + 1
    n, k = _cuint(b, p)
    p += k
    if p + n > len(b):
        raise ValueError("a string runs past its blob")
    return b[p:p + n].decode("utf-8", "replace"), p + n


def fixed_args(sig, val):
    """a custom attribute's fixed arguments: strings, enums and int32 (as int), bool. Stops at any other kind"""
    if len(val) < 2 or val[:2] != b"\x01\x00" or len(sig) < 3:
        return []
    p = 1
    n, k = _cuint(sig, p)
    p += k + 1
    kinds = []
    for _ in range(min(n, 16)):
        t = sig[p]
        p += 1
        if t in (0x11, 0x12):
            _, k = _cuint(sig, p)
            p += k
            kinds.append("enum" if t == 0x11 else "?")
        else:
            kinds.append(t)
    out, p = [], 2
    for t in kinds:
        if t == 0x0E:
            s, p = _ser_string(val, p)
            out.append(s)
        elif t in ("enum", 0x08, 0x09):
            out.append(struct.unpack_from("<i", val, p)[0])
            p += 4
        elif t == 0x02:
            out.append(val[p] != 0)
            p += 1
        else:
            break
    return out


def read(path, retubed):
    """{'assembly', 'asm_version', 'company', 'description', 'title', 'info_version', 'configuration',
        'plugins': [{'guid', 'name', 'version', 'deps': [[guid, min or None]], 'soft': [guid]}],
        'references': [(name, version)], 'typerefs': {(ns, name)}, 'types': [(ns, name)], 'first_game': bool}"""
    pe = retubed.pe_meta()
    if pe is None:
        raise ToolError(f"{retubed.root} has no DLL reader (app\\converter\\recomp\\player\\pe_meta.py). Update RETUBED.", 2)
    try:
        with open(path, "rb") as f:
            data = f.read()
        a = pe.Assembly(data, path)
    except OSError as e:
        raise ToolError(f"{path} cannot be read: {e.strerror or e}")
    except Exception:  # noqa: BLE001  (not managed, or damaged)
        raise ToolError(f"{path} is not a .NET assembly.")
    info = {"assembly": a.name, "asm_version": a.version, "company": "", "description": "", "title": "",
            "info_version": "", "configuration": "", "plugins": [], "references": a.references,
            "typerefs": set(), "types": a.types(), "first_game": False}
    by_type = {}
    for ptid, pidx, (ns, nm), sig, val in a.custom_attributes():
        try:
            if ptid == 0x20 and ns == "System.Reflection" and nm in ASM_ATTRS:
                args = fixed_args(sig, val)
                if args and isinstance(args[0], str):
                    info[ASM_ATTRS[nm]] = args[0]
            elif ptid == 0x02 and ns == "BepInEx" and nm in ("BepInPlugin", "BepInDependency"):
                by_type.setdefault(pidx, []).append((nm, fixed_args(sig, val)))
        except (IndexError, ValueError, struct.error):
            continue
    for t in sorted(by_type):
        attrs = by_type[t]
        args = next((x for n, x in attrs if n == "BepInPlugin" and len(x) >= 3), None)
        if not args or not isinstance(args[0], str):
            continue
        pl = {"guid": args[0], "name": args[1], "version": args[2], "deps": [], "soft": [], "class": a.typedef_name(t)}
        for n, x in attrs:
            if n != "BepInDependency" or not x or not isinstance(x[0], str):
                continue
            if len(x) > 1 and isinstance(x[1], str):
                pl["deps"].append([x[0], x[1] or None])
            elif len(x) > 1 and isinstance(x[1], int) and not x[1] & 1:
                pl["soft"].append(x[0])
            else:
                pl["deps"].append([x[0], None])
        info["plugins"].append(pl)
    for i in range(1, a.count(0x01) + 1):
        info["typerefs"].add(a.typeref_name(i))
    info["first_game"] = any(ns == "FistVR" for ns, _ in info["typerefs"])
    return info
