"""Writes the index: Markdown for people, JSON Lines for tools and LLMs."""

import json
import os
import re

NOTICE = "Generated from your own game files, for your own use. Do not publish."
FORMAT_VERSION = 1
SPLIT_BYTES = 1_500_000
PART_BYTES = 1_000_000
USED_BY_SHOWN = 40

KIND_ORDER = {"value": 0, "field": 1, "property": 2, "event": 3, "ctor": 4, "method": 5}
SECTION = {"value": "Values", "field": "Fields", "property": "Properties", "event": "Events",
           "ctor": "Constructors", "method": "Methods"}


def anchor(clr):
    return re.sub(r"[^a-z0-9]+", "-", clr.lower()).strip("-")


def ns_file_base(ns):
    return re.sub(r"[^A-Za-z0-9_.-]", "_", ns) if ns else "_global"


def retubed_text(label, member=True):
    """Plain words for a RETUBED label."""
    if not label:
        return ""
    if label["kind"] == "renamed":
        s = "RETUBED name for the original %s" % label.get("what", "compiler-generated member")
        if label.get("outer"):
            s += " inside %s" % label["outer"]
        if label.get("original"):
            s += " (originally %s)" % label["original"]
        return s + ", find it by shape"
    if label.get("by") != "original":
        return "RETUBED: added by RETUBED (its naming rules)"
    if label.get("named"):
        return "RETUBED: added by RETUBED, not in the original game"
    return "RETUBED: not in the original game, from RETUBED's repairs or its rebuild"


def official_note(label):
    if label["kind"] == "renamed":
        return "An official PC release keeps the compiler's name."
    return "An official PC release will not have it."


def member_comment(m):
    bits = []
    f = m.get("flags", [])
    label = m.get("retubed")
    if label and not label.get("inherited"):
        bits.append(retubed_text(label))
    if "serialized" in f:
        bits.append("serialized")
    for n in m.get("notes", []):
        bits.append(n)
    if "auto" in f:
        bits.append("auto-property")
    if "field-like" in f:
        bits.append("field-like event")
    if "unity-message" in f:
        bits.append("Unity message")
    if "singleton" in f:
        bits.append("singleton")
    if "async" in f or "iterator" in f or "async-iterator" in f:
        kind = "async" if "async" in f else "iterator" if "iterator" in f else "async iterator"
        if m.get("body"):
            bits.append("%s, body in %s.MoveNext%s" % (kind, m["body"], ", a RETUBED name" if "CG_" in m["body"] else ""))
        else:
            bits.append(kind)
    if "explicit-impl" in f:
        bits.append("explicit interface implementation")
    if "extern" in f:
        bits.append("extern, no IL body")
    if "generic" in f:
        bits.append("generic method")
    if "obsolete" in f:
        bits.append("obsolete")
    if "generated" in f:
        bits.append("compiler-generated")
    return ("  // " + ", ".join(bits)) if bits else ""


def type_markdown(t, used_by, nested_names, file_of):
    out = []
    out.append('<a id="%s"></a>' % anchor(t["clr"]))
    out.append("## %s" % t["name"])
    out.append("")
    facts = ["`%s` in `%s`, %s.dll" % (t["kind"], t["ns"] or "(global)", t["asm"])]
    if t.get("retubed"):
        facts.append("**%s.** %s" % (retubed_text(t["retubed"], member=False), official_note(t["retubed"])))
    if t.get("parent"):
        facts.append("Nested in `%s`" % t["parent"].replace("+", "."))
    if t["unity"]:
        names = []
        for c in t["chain"]:
            c = c.lstrip("?")
            if c == "System.Object":
                break
            names.append(c if c == "UnityEngine.Object" else c.rsplit(".", 1)[-1].replace("+", "."))
        facts.append("Unity: %s (%s)" % (t["unity"], " > ".join(names)))
    elif t["chain"] and t["chain"][0] not in ("System.Object",):
        facts.append("Base types: " + " > ".join(c.lstrip("?").replace("+", ".") for c in t["chain"]))
    msgs = [m["name"] for m in t["members"] if "unity-message" in m["flags"]]
    if msgs:
        facts.append("Unity messages: " + ", ".join(msgs))
    if nested_names:
        facts.append("Nested types: " + ", ".join(
            "[%s](%s#%s)" % (n.rsplit("+", 1)[-1], file_of(n), anchor(n)) for n in nested_names))
    if used_by:
        shown = sorted(used_by)[:USED_BY_SHOWN]
        s = ", ".join("[%s](%s#%s)" % (u.rsplit(".", 1)[-1].replace("+", "."), file_of(u), anchor(u)) for u in shown)
        if len(used_by) > len(shown):
            s += ", and %d more" % (len(used_by) - len(shown))
        facts.append("Used by: " + s)
    out.append("  \n".join(facts))
    out.append("")
    out.append("```csharp")
    for a in t["attrs"]:
        out.append("[%s]" % a)
    if t["kind"] == "delegate":
        out.append(t["decl"])
        out.append("```")
        out.append("")
        return "\n".join(out) + "\n"
    out.append(t["decl"])
    out.append("{")
    members = sorted(t["members"], key=lambda m: KIND_ORDER[m["k"]])
    last = None
    for m in members:
        if m["k"] != last:
            if last is not None:
                out.append("")
            out.append("    // " + SECTION[m["k"]])
            last = m["k"]
        decl = m["decl"]
        if m["k"] == "value":
            decl += ","
        out.append("    " + decl + member_comment(m))
    out.append("}")
    out.append("```")
    out.append("")
    return "\n".join(out) + "\n"


def write_index(out_dir, types, info, stats):
    """types: list of type records from model.Builder. info: versions and assemblies."""
    os.makedirs(out_dir, exist_ok=True)
    os.makedirs(os.path.join(out_dir, "ns"), exist_ok=True)
    os.makedirs(os.path.join(out_dir, "lists"), exist_ok=True)

    by_clr = {t["clr"]: t for t in types}
    used_by = {}
    for t in types:
        for r in t["refs"]:
            if r in by_clr and r != t["clr"]:
                used_by.setdefault(r, set()).add(t["clr"])
    nested = {}
    for t in types:
        if t.get("parent") and t["parent"] in by_clr:
            nested.setdefault(t["parent"], []).append(t["clr"])

    # Group by namespace, render, then split large namespaces into parts.
    groups = {}
    for t in sorted(types, key=lambda t: (t["ns"].lower(), t["clr"].lower())):
        groups.setdefault(t["ns"], []).append(t)
    file_for = {}
    rendered = {}
    placeholder = lambda clr: "\0FILE:%s\0" % clr
    for ns, ts in groups.items():
        for t in ts:
            rendered[t["clr"]] = type_markdown(t, used_by.get(t["clr"], ()), nested.get(t["clr"], []),
                                               placeholder)
    ns_files = {}
    for ns, ts in groups.items():
        base = ns_file_base(ns)
        total = sum(len(rendered[t["clr"]]) for t in ts)
        parts = [[]]
        if total > SPLIT_BYTES:
            size = 0
            for t in ts:
                n = len(rendered[t["clr"]])
                # Keep nested types with their outer type.
                if size + n > PART_BYTES and parts[-1] and not t.get("parent"):
                    parts.append([])
                    size = 0
                parts[-1].append(t)
                size += n
        else:
            parts[0] = ts
        names = []
        for i, part in enumerate(parts, 1):
            fname = "%s.md" % base if len(parts) == 1 else "%s.part%d.md" % (base, i)
            names.append((fname, part))
            for t in part:
                file_for[t["clr"]] = fname
                t["file"] = "ns/" + fname
        ns_files[ns] = names

    def resolve_links(text):
        return re.sub("\0FILE:([^\0]*)\0", lambda m: file_for.get(m.group(1), ""), text)

    header = "> %s\n\n" % NOTICE
    vline = "RETUBED %s, game build %s." % (info["retubed_version"], info["game_build"])
    sizes = {}
    for ns, names in ns_files.items():
        for i, (fname, part) in enumerate(names, 1):
            title = "# Namespace %s" % (ns or "(global)")
            if len(names) > 1:
                title += " (part %d of %d: %s to %s)" % (i, len(names), part[0]["name"], part[-1]["name"])
            body = [title, "", header.strip(), "", vline, ""]
            if len(names) > 1:
                body.append("Parts: " + ", ".join("[%d](%s)" % (j, n) for j, (n, _p) in enumerate(names, 1)))
                body.append("")
            body.append("Types: " + ", ".join("[%s](#%s)" % (t["name"], anchor(t["clr"])) for t in part))
            body.append("")
            text = "\n".join(body) + "\n" + "".join(resolve_links(rendered[t["clr"]]) for t in part)
            path = os.path.join(out_dir, "ns", fname)
            with open(path, "w", encoding="utf-8", newline="\n") as f:
                f.write(text)

    def link(clr, prefix="../"):
        t = by_clr[clr]
        return "[%s](%s%s#%s)" % (t["name"], prefix, t["file"], anchor(clr))

    # JSON Lines.
    jl_path = os.path.join(out_dir, "api.jsonl")
    with open(jl_path, "w", encoding="utf-8", newline="\n") as f:
        about = {
            "k": "about", "notice": NOTICE, "format": FORMAT_VERSION,
            "retubed": info["retubed_version"], "game_build": info["game_build"],
            "read_me": "One JSON object per line. k is the record kind: type, field, property, event, "
                       "ctor, method, or value (an enum value). Type lines come before their members. "
                       "id is a stable ID in the C# XML documentation ID style. decl is the C# declaration. "
                       "Members name their declaring type in 'type' (CLR name, '+' for nested types). "
                       "See llm.md beside this file for every field and flag.",
        }
        f.write(json.dumps(about, ensure_ascii=False) + "\n")
        for t in sorted(types, key=lambda t: (t["asm"].lower(), t["clr"].lower())):
            rec = {"k": "type", "asm": t["asm"], "ns": t["ns"], "type": t["clr"], "name": t["name"],
                   "kind": t["kind"], "id": t["id"], "decl": t["decl"], "access": t["access"],
                   "flags": t["flags"]}
            if t["attrs"]:
                rec["attrs"] = t["attrs"]
            if t["unity"]:
                rec["unity"] = t["unity"]
            if t["chain"] and t["chain"] != ["System.Object"]:
                rec["bases"] = [c.lstrip("?") for c in t["chain"]]
            if t.get("parent"):
                rec["parent"] = t["parent"]
            if t.get("underlying"):
                rec["underlying"] = t["underlying"]
            if t.get("retubed"):
                rec["retubed"] = t["retubed"]
            if nested.get(t["clr"]):
                rec["nested"] = nested[t["clr"]]
            ub = used_by.get(t["clr"])
            if ub:
                rec["used_by"] = sorted(ub)
            rec["file"] = t["file"]
            f.write(json.dumps(rec, ensure_ascii=False) + "\n")
            for m in t["members"]:
                mr = {"k": m["k"], "asm": t["asm"], "type": t["clr"], "name": m["name"], "id": m["id"],
                      "decl": m["decl"], "access": m["access"]}
                if m["static"]:
                    mr["static"] = True
                if m["flags"]:
                    mr["flags"] = m["flags"]
                if m.get("notes"):
                    mr["notes"] = m["notes"]
                if m.get("body"):
                    mr["body"] = m["body"]
                if m.get("retubed"):
                    mr["retubed"] = m["retubed"]
                if m.get("patch"):
                    mr["patch"] = m["patch"]
                f.write(json.dumps(mr, ensure_ascii=False) + "\n")

    # Lists.
    def write_list(name, title, intro, lines):
        with open(os.path.join(out_dir, "lists", name), "w", encoding="utf-8", newline="\n") as f:
            f.write("# %s\n\n%s\n\n%s\n\n%s\n\n" % (title, header.strip(), vline, intro))
            f.write("\n".join(lines) + "\n")

    def sorted_types(pred):
        return sorted((t for t in types if pred(t)), key=lambda t: t["clr"].lower())

    for unity_kind, fname, title in (("MonoBehaviour", "monobehaviours.md", "MonoBehaviours"),
                                     ("ScriptableObject", "scriptableobjects.md", "ScriptableObjects")):
        ts = sorted_types(lambda t: t["unity"] == unity_kind)
        lines = ["| Type | Namespace | Base | Unity messages |", "|---|---|---|---|"]
        for t in ts:
            msgs = ", ".join(m["name"] for m in t["members"] if "unity-message" in m["flags"])
            base = t["chain"][0].rsplit(".", 1)[-1].replace("+", ".") if t["chain"] else ""
            lines.append("| %s | %s | %s | %s |" % (link(t["clr"]), t["ns"] or "(global)", base, msgs))
        write_list(fname, title, "%d types derive from %s." % (len(ts), unity_kind), lines)

    ts = sorted_types(lambda t: t["kind"] == "enum")
    lines = []
    for t in ts:
        vals = ", ".join(m["decl"] for m in t["members"] if m["k"] == "value")
        extra = " [Flags]" if "flags" in t["flags"] else ""
        under = " : " + t["underlying"] if t.get("underlying", "int") != "int" else ""
        lines.append("- %s%s%s: %s" % (link(t["clr"]), under, extra, vals))
    write_list("enums.md", "Enums", "%d enums, with their values." % len(ts), lines)

    singles = []
    for t in sorted(types, key=lambda t: t["clr"].lower()):
        for m in t["members"]:
            if "singleton" in m["flags"]:
                singles.append("- %s: `%s`" % (link(t["clr"]), m["decl"]))
    write_list("singletons.md", "Static singletons",
               "Static fields and properties named Instance, or typed as their own declaring type. "
               "%d found." % len(singles), singles)

    # RETUBED's own.
    rlines = ["Labels from %s." % info.get("retubed_source", "RETUBED's naming rules"), "",
              "A portable mod avoids everything on this page. An official PC release of the game will not have "
              "what RETUBED added, and RETUBED's converter names can change between RETUBED releases.", ""]
    added_types = sorted_types(lambda t: t.get("retubed", {}).get("kind") == "added")
    renamed_types = sorted_types(lambda t: t.get("retubed", {}).get("kind") == "renamed")
    rlines += ["## Types RETUBED added (%d)" % len(added_types), ""]
    for t in added_types:
        rlines.append("- %s (%s)" % (link(t["clr"]), t["asm"]))
    added_members, renamed = [], []
    for t in sorted(types, key=lambda t: t["clr"].lower()):
        if t.get("retubed"):
            continue
        for m in t["members"]:
            lab = m.get("retubed")
            if not lab:
                continue
            line = "- %s: `%s`" % (link(t["clr"]), m["decl"])
            if lab["kind"] == "renamed":
                if lab.get("original"):
                    line += " originally `%s`" % lab["original"]
                renamed.append(line)
            else:
                added_members.append(line)
    rlines += ["", "## Members RETUBED added to the game's types (%d)" % len(added_members), ""] + added_members
    rlines += ["", "## Compiler-generated types under RETUBED names (%d)" % len(renamed_types), "",
               "Closure classes, state machines, and other types the compiler made, named by RETUBED's converter. "
               "Patch targets never name them. They match them by shape.", ""]
    for t in renamed_types:
        rlines.append("- %s%s" % (link(t["clr"]), " originally `%s`" % t["retubed"]["original"]
                                  if t["retubed"].get("original") else ""))
    rlines += ["", "## Names from RETUBED's converter (%d)" % len(renamed), "",
               "These are the game's own code under a name RETUBED's converter made. Find them by shape."
               " See the patching notes.", ""] + renamed
    write_list("retubed.md", "RETUBED's own", "What RETUBED added to the game's assemblies, and the names its "
               "converter made.", rlines)

    sections = [
        ("retubed-name", "Names from RETUBED's converter",
         "The game's own local functions, lambdas, and other compiler-generated members, under a name RETUBED's "
         "converter made from the compiler's name. The name can change between RETUBED releases, and an "
         "official PC release keeps the compiler's name. The targets here find each method by shape: the parts "
         "both names share, and the parameter types."),
        ("async", "Async methods",
         "The method only starts a state machine. The real body runs in MoveNext of the type named. "
         "Patch that MoveNext to change what the method does."),
        ("iterator", "Iterator methods (including coroutines)",
         "The method only creates the enumerator. Patch MoveNext with MethodType.Enumerator, or "
         "AccessTools.EnumeratorMoveNext, to change each step."),
        ("async-iterator", "Async iterator methods", "The body runs in MoveNext of the type named."),
        ("generic", "Generic methods",
         "Harmony patches one closed instance. Reference types share one compiled body."),
        ("generic-type", "Methods of generic types",
         "Patch a closed type, such as the instance the game uses."),
        ("extern", "Extern methods", "No IL body. Harmony cannot patch these."),
        ("abstract", "Abstract and interface methods", "No body. Patch the implementations instead."),
        ("explicit-impl", "Explicit interface implementations",
         "The method name includes the interface name. Use that full name as the method name."),
        ("operator", "Operators", "Patch by the metadata name, such as op_Addition."),
    ]
    plines = ["Some methods need care when you patch them. Each section lists them.", ""]
    counts = {}
    for flag, title, note in sections:
        hits = []
        for t in sorted(types, key=lambda t: t["clr"].lower()):
            for m in t["members"]:
                if flag in m["flags"]:
                    line = "- %s: `%s`" % (link(t["clr"]), m["decl"])
                    if m.get("body"):
                        line += " body in `%s`" % m["body"]
                    hits.append(line)
        counts[flag] = len(hits)
        plines.append("## %s (%d)" % (title, len(hits)))
        plines.append("")
        plines.append(note)
        plines.append("")
        if flag in ("generic-type", "abstract") and len(hits) > 400:
            plines.append("(%d methods. Search api.jsonl for the flag \"%s\".)" % (len(hits), flag))
        else:
            plines.extend(hits)
        plines.append("")
    write_list("patching.md", "Patching notes",
               "Harmony facts read from metadata: which methods need a different patch target.", plines)

    # Index page.
    idx = ["# Game API index", "", header.strip(), "", vline, "",
           "Built %s by gameapi %s from %s." % (info["built"], info["tool_version"], info["managed_label"]), "",
           "RETUBED labels from %s." % info.get("retubed_source", "RETUBED's naming rules"), "",
           "## Assemblies", "", "| Assembly | Version | Types | Members |", "|---|---|---|---|"]
    for asm in info["assemblies"]:
        idx.append("| %s | %s | %d | %d |" % (asm["name"], asm["version"], asm["types"], asm["members"]))
    idx += ["", "## Lists", "",
            "- [MonoBehaviours](lists/monobehaviours.md)",
            "- [ScriptableObjects](lists/scriptableobjects.md)",
            "- [Enums](lists/enums.md)",
            "- [Static singletons](lists/singletons.md)",
            "- [Patching notes](lists/patching.md): async, iterator, generic, extern, and other methods",
            "- [RETUBED's own](lists/retubed.md): what RETUBED added, and names its converter made",
            "", "## Namespaces", "", "| Namespace | Types | File |", "|---|---|---|"]
    for ns in sorted(ns_files, key=str.lower):
        names = ns_files[ns]
        n = sum(len(p) for _f, p in names)
        files = ", ".join("[%s](ns/%s)" % (f, f) for f, _p in names)
        idx.append("| %s | %d | %s |" % (ns or "(global)", n, files))
    idx += ["", "## Searching", "",
            "- `python gameapi.py find <text>` lists matching declarations.",
            "- `python gameapi.py show <Namespace.Type>` prints one type.",
            "- `api.jsonl` has one line per type and member. See [llm.md](llm.md).", ""]
    with open(os.path.join(out_dir, "index.md"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(idx))

    with open(os.path.join(out_dir, "llm.md"), "w", encoding="utf-8", newline="\n") as f:
        f.write(LLM_TEXT.format(notice=NOTICE, vline=vline, out=out_dir,
                                     retubed_source=info.get("retubed_source", "RETUBED's naming rules")))

    stats = dict(stats)
    stats["patch_notes"] = counts
    return stats


LLM_TEXT = """# How to read this index

> {notice}

{vline}

This folder describes the game's code as signatures only: types, fields, properties, events,
constructors, and methods. It has no method bodies.

## Files

- `api.jsonl`: one JSON object per line. Search it with grep, or load only the lines you need.
- `ns/<Namespace>.md`: the same types as C# declarations, for people. Large namespaces are split into parts.
- `lists/`: MonoBehaviours, ScriptableObjects, enums, static singletons, and patching notes.
- `manifest.json`: versions, assemblies, counts, and when the index was built.

## Asking instead of reading

Run these from the gameapi folder. They print only what matches.

- `python gameapi.py find <text> --index "{out}"` finds members and types whose name contains the text.
  Add `--kind method` (or type, field, property, event, ctor, value), `--type <TypeName>`, `--decl` to
  search whole declarations, `--regex`, `--patch` to print Harmony targets, and `--limit N`.
- `python gameapi.py show <Namespace.Type> --index "{out}"` prints one type in full. Add `--patch`.

## Records in api.jsonl

The first line has k = "about". Every other line is one type or one member.
A type line comes before the lines of its members.

Type lines (k = "type"):
- `asm`: assembly name. `ns`: namespace. `type`: CLR full name, with `+` for nested types.
- `name`: C# name. `kind`: class, struct, enum, interface, or delegate. `decl`: C# declaration.
- `id`: XML documentation ID, such as `T:Namespace.Outer.Inner`. `access`: public, internal, private, and so on.
- `unity`: MonoBehaviour, ScriptableObject, Component, or UnityEngine.Object, when the type derives from one.
- `bases`: base types, nearest first. `attrs`: attributes. `nested`: nested types. `parent`: the outer type.
- `used_by`: types in this index whose signatures mention this type. `file`: its Markdown file.
- `flags`: generic, nested, flags (a [Flags] enum), generated.

Member lines (k = field, property, event, ctor, method, or value):
- `type`: the declaring type, as a CLR name. `name`: the metadata name. `decl`: the C# declaration.
- `id`: XML documentation ID, such as `M:Namespace.Type.Method(System.Int32,System.Single@)`.
  Overloads have different IDs. `@` marks ref and out parameters.
- `access` and `static`.
- `notes`: field attributes such as SerializeField, NonSerialized, or FormerlySerializedAs.
- `body`: for async and iterator methods, the generated type whose MoveNext holds the real body.
- `patch`: a Harmony target. For properties and events it is an object with get, set, add, and remove.

## Flags

- `serialized`: Unity serializes this field (public or [SerializeField], not static, const, readonly,
  or [NonSerialized], in a Unity object or a [Serializable] type). The field's own type is not checked.
- `static`, `const`, `readonly`, `virtual`, `override`, `abstract`, `extern`.
- `auto`: an auto-property. Its backing field is `<Name>k__BackingField`.
- `field-like`: an event with a backing field of the same name.
- `indexer`, `init`, `operator`, `conversion`, `extension`, `finalizer`, `static-ctor`, `obsolete`.
- `explicit-impl`: an explicit interface implementation. The metadata name includes the interface.
- `generic`: a generic method. `generic-type`: a member of a generic type.
- `async`, `iterator`, `async-iterator`: see `body`.
- `unity-message`: Awake, Start, Update, and the other Unity messages, declared on a Unity object.
- `singleton`: a static Instance member, or a static member typed as its own declaring type.

## RETUBED's own

RETUBED rebuilt this game for PC, and it added some types and members to the game's assemblies. They are
labeled. Labels come from {retubed_source}.

- `retubed` on a line is an object. `kind` is `added` (RETUBED added it, and the original game does not have
  it) or `renamed` (the game's own compiler-generated code, under a name RETUBED's converter made: local
  functions, lambdas, closure classes and structs, and state machines). The converter turns each `<` into
  `CG_` and each `>` and `|` into `_`, and drops a final `_`: `<>c__DisplayClass9_0` is `CG__c__DisplayClass9_0`.
- `by` says how it is known: `original` (it is missing from the original game's own metadata) or `name`
  (RETUBED's naming rules). `inherited` means the whole type is RETUBED's.
- For `renamed`: `what` (local function, lambda, closure class, state machine, and so on), `outer` (the
  method it belongs to), and `original` (the compiler's name, when known; for a type, its full CLR name).
- The flags `retubed` and `retubed-name` say the same, for grep.

A mod that should work on an official PC release later does not use `added` members. It finds `renamed`
methods and types by shape, never by exact name, in either spelling. `lists/retubed.md` lists them all.

## Patch targets

- `[HarmonyPatch(...)]` lines can be used as written on a patch class.
- `TargetMethod: <expression>` means the target cannot be written as an attribute, usually because a
  type is not public. Use it in `static MethodBase TargetMethod() => <expression>;` on the patch class.
- `| MoveNext: ...` gives a second target for the real body of an async or iterator method. It finds the
  state machine through the method itself, never by its name.
- `cannot patch: ...` explains why there is no target.
- Targets never name a compiler-generated method or type. They match it by shape: `m.Name.Contains(...)`
  with the parts both spellings share, the parameters (a compiler-generated parameter type by its name parts,
  by reference or not, and the type it is nested in), and `AccessTools.FirstInner` for a compiler-generated
  declaring type. Ordinal numbers are left out unless two members of one type would otherwise match.
- The flag `unstable-target` marks the few targets that must use an exact compiler-generated name, because
  RETUBED's build has two types of the same shape. The name may change between releases.

## Limits

Signatures only. This index cannot tell what a method does, who calls it, or whether the JIT inlines it.
Read the game's behavior in your own tools, and test every patch in the game.
"""
