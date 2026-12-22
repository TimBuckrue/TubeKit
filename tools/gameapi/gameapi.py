"""gameapi: lists the game's classes and members from your own RETUBED install.

Build an index:   python gameapi.py --retubed C:\\RETUBED [--out <folder>]
Search it:        python gameapi.py find <text> [--kind method|field|property|event|ctor|type|value]
Show one type:    python gameapi.py show <Namespace.Type>
Compare indexes:  python gameapi.py diff <old index> <new index>
List assemblies:  python gameapi.py assemblies --retubed C:\\RETUBED

Signatures only. It never reads method bodies and makes no network requests.
"""

import argparse
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from gameapi_core import TOOL_VERSION  # noqa: E402
from gameapi_core import build as B  # noqa: E402
from gameapi_core import query as Q  # noqa: E402

COMMANDS = ("build", "find", "show", "diff", "assemblies")


def default_root():
    return os.path.join(os.path.expanduser("~"), "TubeKit", "gameapi")


def latest_file():
    return os.path.join(default_root(), "latest.txt")


def find_index(given):
    if given:
        return given
    env = os.environ.get("GAMEAPI_INDEX")
    if env:
        return env
    if os.path.isfile("api.jsonl"):
        return "."
    try:
        with open(latest_file(), encoding="utf-8") as f:
            p = f.read().strip()
        if p:
            return p
    except OSError:
        pass
    raise Q.IndexError_("No index found. Build one with: python gameapi.py --retubed C:\\RETUBED. "
                        "Or pass --index <folder>.")


def safe_folder_name(s):
    return "".join(c if c.isalnum() or c in ".-_" else "_" for c in s)


def cmd_build(args):
    if not args.retubed and not args.managed:
        raise B.BuildError("Give your RETUBED folder with --retubed, such as --retubed C:\\RETUBED.")
    retubed = os.path.abspath(args.retubed) if args.retubed else None
    mdir = os.path.abspath(args.managed) if args.managed else B.managed_dir(retubed)
    if not os.path.isdir(mdir):
        raise B.BuildError("No game files at %s. Start RETUBED once so it builds the game, then try again." % mdir)
    roots = tuple(args.root) if args.root else B.DEFAULT_ROOTS
    entries = B.classify(mdir, roots)
    chosen = B.choose(entries, args.add or (), args.remove or (), args.all)
    if not chosen:
        raise B.BuildError("No assemblies chosen. Use --add <name> or --all.")
    info = B.read_versions(retubed)
    used_default = not args.out
    if args.out:
        out = os.path.abspath(args.out)
    else:
        out = os.path.join(default_root(), safe_folder_name("%s_%s" % (info["retubed_version"], info["game_build"])))
    print("Reading %d assemblies: %s" % (len(chosen), ", ".join(e["name"] for e in chosen)))
    if args.all:
        print("--all includes Unity and .NET assemblies. The index will be large.")
    man = B.build(mdir, out, chosen, retubed=retubed, include_generated=args.generated,
                  original_path=args.original, use_original=not args.no_original)
    if used_default:
        os.makedirs(default_root(), exist_ok=True)
        with open(latest_file(), "w", encoding="utf-8") as f:
            f.write(out + "\n")
    c = man["counts"]
    print("RETUBED %s, game build %s" % (man["retubed_version"], man["game_build"]))
    print("%d types, %d members (%d compiler-generated types and %d members folded)" % (
        c["types"], c["members"], c["generated_types_folded"], c["generated_members_folded"]))
    print("%d files, %.1f MB, in %.1f seconds" % (man["output_files"], man["output_bytes"] / 1e6,
                                                  man["seconds"]["total"]))
    lab = man["retubed_labels"]
    print("RETUBED's own: %d types and %d members added, %d converter names. Labels from %s." % (
        lab["types_added"], lab["members_added"], lab["converter_names"], lab["source"]))
    if lab.get("problem"):
        print("Note: %s, so labels use RETUBED's naming rules only." % lab["problem"])
    print("Index: %s" % out)
    print("Start with %s" % os.path.join(out, "index.md"))
    print(B.NOTICE)
    return 0


def cmd_assemblies(args):
    if not args.retubed and not args.managed:
        raise B.BuildError("Give your RETUBED folder with --retubed.")
    mdir = os.path.abspath(args.managed) if args.managed else B.managed_dir(os.path.abspath(args.retubed))
    roots = tuple(args.root) if args.root else B.DEFAULT_ROOTS
    entries = B.classify(mdir, roots)
    w = max(len(e["name"]) for e in entries)
    for e in entries:
        mark = "*" if e["game"] else " "
        print("%s %-*s  %-11s %s" % (mark, w, e["name"], e["category"], e["reason"]))
    print()
    print("* = indexed by default. Change the set with --add <name>, --remove <name>, or --all.")
    return 0


def cmd_find(args):
    index = find_index(args.index)
    kind = None if args.kind in (None, "any") else args.kind
    hits = Q.find(index, args.text, kind=kind, type_filter=args.type, in_decl=args.decl,
                  regex=args.regex, asm=args.asm)
    if args.json:
        for h in hits[:args.limit]:
            print(Q.json.dumps(h, ensure_ascii=False))
        return 0
    print(Q.format_hits(hits, args.limit, patch=args.patch))
    return 0


def cmd_show(args):
    index = find_index(args.index)
    t, members, cands = Q.load_type(index, args.type)
    if t is None:
        if cands:
            print("More than one type matches. Use the full name:")
            for c in cands[:50]:
                print("  %s  (%s, %s)" % (c["type"], c["kind"], c["asm"]))
            if len(cands) > 50:
                print("  and %d more" % (len(cands) - 50))
        else:
            print("No type named %s. Try: python gameapi.py find %s --kind type" % (args.type, args.type))
        return 1
    print(Q.format_type(t, members, patch=args.patch))
    return 0


def cmd_diff(args):
    d = Q.diff(args.old, args.new)
    text = Q.format_diff(d)
    if args.out:
        with open(args.out, "w", encoding="utf-8", newline="\n") as f:
            f.write(text)
        c = d["counts"]
        print("Wrote %s: %d types added, %d removed, %d members added, %d removed, %d signatures changed, "
              "%d other changes." % (args.out, c["types_added"], c["types_removed"], c["members_added"],
                                     c["members_removed"], c["signature_changed"], c["changed"]))
    else:
        sys.stdout.write(text)
    return 0


def parser():
    p = argparse.ArgumentParser(prog="gameapi.py", description=__doc__.split("\n")[0],
                                formatter_class=argparse.RawDescriptionHelpFormatter,
                                epilog="\n".join(__doc__.split("\n")[2:]))
    p.add_argument("--version", action="version", version="gameapi " + TOOL_VERSION)
    sub = p.add_subparsers(dest="cmd")

    def scope_args(sp):
        sp.add_argument("--retubed", help="your RETUBED folder, such as C:\\RETUBED")
        sp.add_argument("--managed", help="index the DLLs in this folder instead (no version stamp)")
        sp.add_argument("--root", action="append",
                        help="assembly name prefix that marks the game's own code (default: Footlong)")

    b = sub.add_parser("build", help="build an index from your install (the default command)")
    scope_args(b)
    b.add_argument("--out", help="output folder (default: TubeKit\\gameapi\\<version> in your user folder)")
    b.add_argument("--add", action="append", help="also index this assembly, such as --add Sirenix.Serialization")
    b.add_argument("--remove", action="append", help="leave this assembly out")
    b.add_argument("--all", action="store_true", help="index every assembly, including Unity and .NET")
    b.add_argument("--generated", action="store_true",
                   help="include compiler-generated types and members (closures, state machines)")
    b.add_argument("--original", help="the original game's APK or global-metadata.dat, to label what RETUBED "
                                      "added (default: the APK in your install)")
    b.add_argument("--no-original", action="store_true", help="label RETUBED's own by its naming rules only")
    b.set_defaults(func=cmd_build)

    a = sub.add_parser("assemblies", help="list the assemblies and which ones are indexed by default")
    scope_args(a)
    a.set_defaults(func=cmd_assemblies)

    f = sub.add_parser("find", help="find types and members by name")
    f.add_argument("text", help="text to find in Namespace.Type.Member names")
    f.add_argument("--kind", choices=["any", "type", "member", "field", "property", "event", "ctor", "method",
                                      "value"])
    f.add_argument("--type", help="only members of types whose name matches this")
    f.add_argument("--asm", help="only this assembly")
    f.add_argument("--decl", action="store_true", help="search whole declarations, such as parameter types")
    f.add_argument("--regex", action="store_true", help="the text is a regular expression")
    f.add_argument("--patch", action="store_true", help="print Harmony patch targets")
    f.add_argument("--json", action="store_true", help="print the raw JSON lines")
    f.add_argument("--limit", type=int, default=60)
    f.add_argument("--index", help="index folder (default: the last one built)")
    f.set_defaults(func=cmd_find)

    s = sub.add_parser("show", help="print one type in full")
    s.add_argument("type", help="Namespace.Type, Outer.Inner, or a short name")
    s.add_argument("--patch", action="store_true", help="print Harmony patch targets")
    s.add_argument("--index", help="index folder (default: the last one built)")
    s.set_defaults(func=cmd_show)

    d = sub.add_parser("diff", help="compare two indexes, such as before and after a game update")
    d.add_argument("old")
    d.add_argument("new")
    d.add_argument("--out", help="write the report to this Markdown file")
    d.set_defaults(func=cmd_diff)
    return p


def main(argv=None):
    argv = list(sys.argv[1:] if argv is None else argv)
    if argv and argv[0].startswith("--") and argv[0] not in ("--help", "--version"):
        argv.insert(0, "build")
    p = parser()
    args = p.parse_args(argv)
    if not args.cmd:
        p.print_help()
        return 2
    try:
        return args.func(args)
    except (B.BuildError, Q.IndexError_) as e:
        print("gameapi: " + str(e), file=sys.stderr)
        return 1


if __name__ == "__main__":
    try:
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    except AttributeError:
        pass
    sys.exit(main())
