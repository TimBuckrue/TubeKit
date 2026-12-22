"""find, show, and diff over an index's api.jsonl."""

import json
import os
import re

from .output import member_comment, retubed_text, official_note, KIND_ORDER, SECTION

MEMBER_KINDS = ("field", "property", "event", "ctor", "method", "value")


class IndexError_(Exception):
    pass


def jsonl_path(index):
    if os.path.isdir(index):
        p = os.path.join(index, "api.jsonl")
    else:
        p = index
    if not os.path.isfile(p):
        raise IndexError_("No api.jsonl at %s. Build an index first." % index)
    return p


def read_about(index):
    with open(jsonl_path(index), encoding="utf-8") as f:
        first = f.readline()
    try:
        rec = json.loads(first)
    except ValueError:
        return {}
    return rec if rec.get("k") == "about" else {}


def iter_lines(index):
    with open(jsonl_path(index), encoding="utf-8") as f:
        for line in f:
            if line.startswith('{"k": "about"'):
                continue
            yield line


def qualified(rec):
    t = rec["type"].replace("+", ".")
    return t if rec["k"] == "type" else t + "." + rec["name"]


def find(index, text, kind=None, type_filter=None, in_decl=False, regex=False, asm=None, cap=20000):
    """Returns matching records, best matches first."""
    if regex:
        pat = re.compile(text, re.IGNORECASE)
        pre = None
    else:
        pat = None
        pre = text.lower()
    tf = type_filter.lower() if type_filter else None
    hits = []
    for line in iter_lines(index):
        if pre is not None and pre not in line.lower():
            continue
        rec = json.loads(line)
        if kind:
            if kind == "member":
                if rec["k"] == "type":
                    continue
            elif rec["k"] != kind:
                continue
        if asm and rec["asm"].lower() != asm.lower():
            continue
        if tf:
            tname = rec["type"].lower().replace("+", ".")
            if not (tname == tf or tname.endswith("." + tf) or tf in tname.rsplit(".", 1)[-1]):
                continue
        hay = rec["decl"] if in_decl else qualified(rec)
        if pat is not None:
            if not pat.search(hay):
                continue
        elif pre not in hay.lower():
            continue
        hits.append(rec)
        if len(hits) >= cap:
            break

    def rank(rec):
        name = rec["name"].lower() if rec["k"] != "type" else rec["type"].rsplit(".", 1)[-1].rsplit("+", 1)[-1].lower()
        t = text.lower()
        if regex or in_decl:
            r = 0
        elif name == t or qualified(rec).lower() == t:
            r = 0
        elif name.startswith(t):
            r = 1
        else:
            r = 2
        return (r, 0 if rec["k"] == "type" else 1, rec["type"].lower(), KIND_ORDER.get(rec["k"], 9))
    hits.sort(key=rank)
    return hits


def format_hits(hits, limit, patch=False):
    out = []
    shown = hits[:limit]
    last_type = None
    for rec in shown:
        if rec["k"] == "type":
            out.append("%s  (%s%s, %s)%s" % (rec["type"], rec["kind"], ", " + rec["unity"] if rec.get("unity") else "",
                                             rec["asm"], "  [%s]" % retubed_text(rec["retubed"], False)
                                             if rec.get("retubed") else ""))
            out.append("    " + rec["decl"])
            last_type = None
            continue
        if rec["type"] != last_type:
            lab = rec.get("retubed")
            out.append("%s  (%s)%s" % (rec["type"], rec["asm"], "  [%s]" % retubed_text(lab, False)
                                       if lab and lab.get("inherited") else ""))
            last_type = rec["type"]
        out.append("    " + rec["decl"] + member_comment(rec))
        if patch and rec.get("patch"):
            out += ["        patch: " + p for p in patch_lines(rec["patch"])]
    if len(hits) > len(shown):
        out.append("")
        out.append("%d matches, %d shown. Use --limit to see more, or --kind and --type to narrow." % (
            len(hits), len(shown)))
    elif not hits:
        out.append("No matches.")
    return "\n".join(out)


def patch_lines(p):
    if isinstance(p, dict):
        return ["%s: %s" % (k, v) for k, v in p.items()]
    return [p]


def load_type(index, name):
    """Finds one type by CLR name, C# name, doc ID, or short name. Returns (type, members, candidates)."""
    want = name.strip()
    if want.startswith("T:"):
        want = want[2:]
    wl = want.lower().replace("+", ".")
    # Box<T>.Lid<U> and Box`1.Lid`1 both become box.lid.
    plain_want = re.sub(r"`\d+", "", re.sub(r"<[^<>]*>", "", wl))
    candidates = []
    members = []
    found = None
    for line in iter_lines(index):
        if line.startswith('{"k": "type"'):
            if found is not None:
                break
            rec = json.loads(line)
            clr = rec["type"].lower()
            dotted = clr.replace("+", ".")
            plain = re.sub(r"`\d+", "", dotted)
            if clr == want.lower() or dotted == wl or plain == plain_want:
                found = rec
                continue
            if plain.endswith("." + plain_want):
                candidates.append(rec)
        elif found is not None:
            members.append(json.loads(line))
    if found is None and len(candidates) == 1:
        return load_type(index, candidates[0]["type"])
    return found, members, candidates


def format_type(t, members, patch=False):
    out = ["// %s, %s in %s.dll" % (t["type"], t["kind"], t["asm"]),
           "// " + "Generated from your own game files, for your own use. Do not publish."]
    if t.get("retubed"):
        out.append("// %s. %s" % (retubed_text(t["retubed"], False), official_note(t["retubed"])))
    if t.get("parent"):
        out.append("// Nested in " + t["parent"])
    if t.get("bases"):
        out.append("// Bases: " + " > ".join(t["bases"]))
    if t.get("unity"):
        out.append("// Unity: " + t["unity"])
    msgs = [m["name"] for m in members if "unity-message" in m.get("flags", [])]
    if msgs:
        out.append("// Unity messages: " + ", ".join(msgs))
    if t.get("nested"):
        out.append("// Nested types: " + ", ".join(t["nested"]))
    if t.get("used_by"):
        ub = t["used_by"]
        out.append("// Used by: " + ", ".join(ub[:30]) + (", and %d more" % (len(ub) - 30) if len(ub) > 30 else ""))
    for a in t.get("attrs", []):
        out.append("[%s]" % a)
    out.append(t["decl"])
    if t["kind"] == "delegate":
        return "\n".join(out)
    out.append("{")
    last = None
    for m in sorted(members, key=lambda m: KIND_ORDER.get(m["k"], 9)):
        if m["k"] != last:
            if last is not None:
                out.append("")
            out.append("    // " + SECTION[m["k"]])
            last = m["k"]
        out.append("    " + m["decl"] + ("," if m["k"] == "value" else "") + member_comment(m))
        if patch and m.get("patch"):
            out += ["    //   patch: " + p for p in patch_lines(m["patch"])]
    out.append("}")
    return "\n".join(out)


# ---- diff -------------------------------------------------------------------

def _load_all(index):
    recs = {}
    for line in iter_lines(index):
        rec = json.loads(line)
        recs[(rec["asm"], rec["id"])] = rec
    return recs


def _shape(rec):
    """The parts of a record that matter for a change."""
    flags = sorted(f for f in rec.get("flags", []))
    s = {"decl": rec["decl"], "flags": [f for f in flags if f not in ("retubed", "retubed-name")]}
    if rec["k"] == "type":
        s["bases"] = rec.get("bases", [])
        s["attrs"] = rec.get("attrs", [])
    else:
        s["notes"] = rec.get("notes", [])
        s["body"] = rec.get("body")
    return s


def diff(old_index, new_index):
    old = _load_all(old_index)
    new = _load_all(new_index)
    old_about = read_about(old_index)
    new_about = read_about(new_index)
    old_types = {(k[0], r["type"]) for k, r in old.items() if r["k"] == "type"}
    new_types = {(k[0], r["type"]) for k, r in new.items() if r["k"] == "type"}
    removed_types = old_types - new_types
    added_types = new_types - old_types
    per_type = {}
    counts = {"types_added": len(added_types), "types_removed": len(removed_types),
              "members_added": 0, "members_removed": 0, "changed": 0, "signature_changed": 0}

    def bucket(asm, typ):
        return per_type.setdefault((asm, typ), {"removed": [], "added": [], "changed": [], "resigned": []})

    for key, r in old.items():
        if key not in new:
            if r["k"] == "type" or (r["asm"], r["type"]) in removed_types:
                continue
            bucket(r["asm"], r["type"])["removed"].append(r)
        else:
            n = new[key]
            if _shape(r) != _shape(n):
                bucket(r["asm"], r["type"])["changed"].append((r, n))
    for key, r in new.items():
        if key not in old:
            if r["k"] == "type" or (r["asm"], r["type"]) in added_types:
                continue
            bucket(r["asm"], r["type"])["added"].append(r)
    # Pair a removed and an added member with the same name and kind: a signature change.
    for b in per_type.values():
        for r in list(b["removed"]):
            same = [a for a in b["added"] if a["name"] == r["name"] and a["k"] == r["k"]]
            olds = [x for x in b["removed"] if x["name"] == r["name"] and x["k"] == r["k"]]
            if len(same) == 1 and len(olds) == 1:
                b["removed"].remove(r)
                b["added"].remove(same[0])
                b["resigned"].append((r, same[0]))
        counts["members_added"] += len(b["added"])
        counts["members_removed"] += len(b["removed"])
        counts["changed"] += len(b["changed"])
        counts["signature_changed"] += len(b["resigned"])
    return {"old": old_about, "new": new_about, "counts": counts,
            "added_types": sorted(added_types), "removed_types": sorted(removed_types),
            "per_type": per_type, "old_recs": old, "new_recs": new}


def _mark(*recs):
    """A comment for a diff line when the change is RETUBED's, not the game's."""
    for r in recs:
        if r and r.get("retubed"):
            return "  // RETUBED" if r["retubed"]["kind"] == "added" else "  // RETUBED name"
    return ""


def _is_retubed(*recs):
    return any(r and r.get("retubed") for r in recs)


def format_diff(d):
    o, n = d["old"], d["new"]
    c = d["counts"]
    out = ["# Game API changes", "",
           "> Generated from your own game files, for your own use. Do not publish.", "",
           "Old: RETUBED %s, game build %s." % (o.get("retubed", "?"), o.get("game_build", "?")),
           "New: RETUBED %s, game build %s." % (n.get("retubed", "?"), n.get("game_build", "?")), "",
           "- Types added: %d" % c["types_added"],
           "- Types removed: %d" % c["types_removed"],
           "- Members added: %d" % c["members_added"],
           "- Members removed: %d" % c["members_removed"],
           "- Signatures changed: %d" % c["signature_changed"],
           "- Other changes (access, modifiers, flags, attributes): %d" % c["changed"],
           "- Of these, RETUBED's own (marked `// RETUBED`): %d" % retubed_changes(d), ""]
    if d["removed_types"]:
        out += ["## Removed types", ""]
        for asm, t in d["removed_types"]:
            nm = sum(1 for (a2, _i), r in d["old_recs"].items() if a2 == asm and r["type"] == t and r["k"] != "type")
            out.append("- `%s` (%s, %d members)%s" % (t, asm, nm, " RETUBED" if _is_retubed(
                d["old_recs"].get((asm, "T:" + t.replace("+", ".")))) else ""))
        out.append("")
    if d["added_types"]:
        out += ["## Added types", ""]
        for asm, t in d["added_types"]:
            out.append("- `%s` (%s)%s" % (t, asm, " RETUBED" if _is_retubed(
                d["new_recs"].get((asm, "T:" + t.replace("+", ".")))) else ""))
        out.append("")
    changed = {k: v for k, v in d["per_type"].items() if any(v.values())}
    if changed:
        out += ["## Changed types", ""]
        for (asm, t) in sorted(changed, key=lambda k: (k[0].lower(), k[1].lower())):
            b = changed[(asm, t)]
            out.append("### %s (%s)" % (t, asm))
            out.append("")
            out.append("```diff")
            for r in b["removed"]:
                out.append("- " + r["decl"] + _mark(r))
            for r, a in b["resigned"]:
                out.append("- " + r["decl"] + _mark(r, a))
                out.append("+ " + a["decl"] + _mark(r, a))
            for r, a in b["changed"]:
                if r["decl"] != a["decl"]:
                    out.append("- " + r["decl"] + _mark(r, a))
                    out.append("+ " + a["decl"] + _mark(r, a))
                else:
                    fo, fn = set(_shape(r)["flags"]), set(_shape(a)["flags"])
                    what = []
                    if fo - fn:
                        what.append("lost " + ", ".join(sorted(fo - fn)))
                    if fn - fo:
                        what.append("gained " + ", ".join(sorted(fn - fo)))
                    if not what:
                        what.append("attributes or notes changed")
                    out.append("! %s  // %s%s" % (a["decl"], ", ".join(what), _mark(r, a).replace("  //", ",")))
            for a in b["added"]:
                out.append("+ " + a["decl"] + _mark(a))
            out.append("```")
            out.append("")
    if not d["added_types"] and not d["removed_types"] and not changed:
        out.append("No changes.")
    return "\n".join(out) + "\n"


def retubed_changes(d):
    """How many of the counted changes are RETUBED's own."""
    n = 0
    for asm, t in d["added_types"]:
        n += _is_retubed(d["new_recs"].get((asm, "T:" + t.replace("+", "."))))
    for asm, t in d["removed_types"]:
        n += _is_retubed(d["old_recs"].get((asm, "T:" + t.replace("+", "."))))
    for b in d["per_type"].values():
        n += sum(_is_retubed(r) for r in b["removed"] + b["added"])
        n += sum(_is_retubed(r, a) for r, a in b["resigned"] + b["changed"])
    return n