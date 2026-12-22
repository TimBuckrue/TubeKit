"""Sets TubeKit's version in every place that names it, or checks that they all agree.

    python tools\\set_version.py --check          list every place that disagrees with src\\Core\\TubeKitInfo.cs
    python tools\\set_version.py 1.0.0            set 1.0.0 everywhere, then check
    python tools\\set_version.py 1.0.0 --dry-run  say what would change, change nothing

The places (PLACES below): the plugin (TubeKitInfo.Version and the assembly's version), the tools' and the converter's
VERSION, the converter's producer in origin.py's example, the Unity package's package.json and its exporter's producer,
the API listing and the reference page that print TubeKitInfo.Version and TubeFeatures.NotYet, DESIGN.md's copy of
TubeKitInfo, the results file's example in results.py, the converter's producer in the docs' first-game mod
(tests\\docs\\shotmod\\h3vr\\OldPistol), the newest heading of docs\\CHANGES.md, and in every doc the
sentences that name the TubeKit being installed: its log line ("TubeKit 1.0.0 for game build ..."), its zip
(H3VR2-TubeKit-1.0.0.zip), its row on the Mods page, and "TubeKit 1.0.0 is made for" and "was made for".

A version that never shipped is replaced everywhere. When docs\\CHANGES.md's newest heading is the current version with
"(not released yet)", no player has seen that version, so every other mention of it moves too: the oldest TubeKit a
feature needs (such as SoundExport.SoundsVersion and "needs TubeKit 1.2.0 or newer"), the test mods' minimums, and the
docs. The heading keeps "(not released yet)" with the new version. When the current version is released, its mentions
stay (they name the release that added something), and a new heading "## <version> (not released yet)" is added above
it.

A design note (docs\\DESIGN.md and the other *_DESIGN.md) that the tree does not hold, as the published tree does not,
is skipped with one line that says so.

--check also refuses a feature minimum of the Unity package (an internal const string ...Version in its Editor
code, such as ItemExporter.ActionsVersion) that is newer than TubeKitInfo.Version: a feature of the version under way
is named by the current number, never by a guess at the next release's.

What it does not touch: a mod's own minimum such as "tubekit": "1.0.0" in the template, the version of each feature
that shipped, docs\\research, and the game build and RETUBED version (see TubeKitInfo.BuiltForGameBuild).

After a change: rebuild TubeKit (tools\\build.py), and run tests\\test_api.py and tests\\docs\\test_docs.py.
Exit status: 0 everything agrees (after the change), 1 a place disagrees or is missing, 2 bad arguments.
Standard library only, so it runs on RETUBED's own Python.
"""
import argparse
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, ".."))

V = r"\d+\.\d+\.\d+(?:-[0-9A-Za-z.]+)?"
VERSION_RE = re.compile(r"^" + V + r"$")
SOURCE = os.path.join("src", "Core", "TubeKitInfo.cs")
CHANGES = os.path.join("docs", "CHANGES.md")

# (file, pattern with one group for the version, how many matches at least). Every match must be the current version
PLACES = [
    (SOURCE, r'public const string Version = "(' + V + r')"', 1),
    (os.path.join("src", "Core", "AssemblyInfo.cs"), r'AssemblyVersion\("(\d+\.\d+\.\d+)\.0"\)', 1),
    (os.path.join("src", "Core", "AssemblyInfo.cs"), r'AssemblyFileVersion\("(\d+\.\d+\.\d+)\.0"\)', 1),
    (os.path.join("tools", "tk", "__init__.py"), r'^VERSION = "(' + V + r')"', 1),
    (os.path.join("python", "tubekit_py", "__init__.py"), r'^VERSION = "(' + V + r')"', 1),
    (os.path.join("python", "tubekit_py", "origin.py"), r'"producer": "tubekit_py (' + V + r')"', 1),
    (os.path.join("unity", "com.retubed.tubekit", "package.json"), r'^  "version": "(' + V + r')"', 1),
    (os.path.join("unity", "com.retubed.tubekit", "Editor", "Export", "ItemExporter.cs"),
     r'Producer = "TubeKit for Unity (' + V + r')"', 1),
    (os.path.join("tests", "api", "TubeKit.api.txt"), r'public const string Version = "(' + V + r')"', 1),
    (os.path.join("tests", "api", "TubeKit.api.txt"), r'not implemented yet in TubeKit (' + V + r')"', 1),
    (os.path.join("docs", "reference", "core.md"), r'public const string Version = "(' + V + r')";', 1),
    (os.path.join("docs", "reference", "core.md"), r'not implemented yet in TubeKit (' + V + r')"', 1),
    (os.path.join("docs", "DESIGN.md"), r'Name = "TubeKit", Version = "(' + V + r')";', 1),
    (os.path.join("tools", "tk", "results.py"), r'"tubekit": "(' + V + r')", "retubed"', 1),
] + [
    # the docs' first-game mod as the converter writes it (tests\docs\test_oldpistol.py compares it byte for byte)
    (os.path.join("tests", "docs", "shotmod", "h3vr", "OldPistol", f), r'"producer": "tubekit_py (' + V + r')"', 1)
    for f in ("items.json", "report.json", "tubekit.origin.json")
]

# sentences of any doc that name the TubeKit being installed (README.md, docs, the Unity package's and the template's
# README). Each may be absent from a file
DOC_SENTENCES = [
    r"TubeKit (" + V + r") for game build",
    r"TubeKit (" + V + r") was made for game build",
    r"TubeKit (" + V + r") is made for",
    r"H3VR2-TubeKit-(" + V + r")\.zip",
    r"lists TubeKit (" + V + r"),",
    r"with its version, (" + V + r") \(",
    r"the line with `TubeKit (" + V + r")`",
]
DOC_ROOTS = ["README.md", "docs", os.path.join("unity", "com.retubed.tubekit"), "template"]

# the oldest TubeKit each feature of the Unity package needs (ItemExporter.ActionsVersion, LevelExporter.LevelsVersion,
# SoundExport.SoundsVersion, and the rest): never newer than the TubeKit being made. A feature of the version under
# way names it by its current number, as everything else does, so a change of version moves it with every other
# mention while the version is unreleased, and keeps it once released
FEATURE_ROOT = os.path.join("unity", "com.retubed.tubekit", "Editor")
FEATURE_MINIMUM = re.compile(r'internal const string (\w+Version) = "(' + V + r')"')

# the text files an unreleased version is replaced in
TEXT = (".md", ".cs", ".py", ".json", ".txt", ".cmd", ".csproj", ".asmdef", ".yml", ".yaml")
SKIP_DIRS = {".git", "build", "dist", "_out", "_check", "Library", "Temp", "Logs", "obj", "__pycache__", "img",
             "selftest_out", "UserSettings", "TubeKitBuild"}
SKIP_PATHS = {os.path.join("docs", "research")}
# this tool and its test name versions as examples
SKIP_FILES = {os.path.join("tools", "set_version.py"), os.path.join("tests", "tools", "test_set_version.py")}

# the private design notes, which the published tree leaves out: a place in one of them is skipped when it is absent
DESIGN_NOTES = {os.path.join("docs", n) for n in ("DESIGN.md", "HANDS_DESIGN.md", "TEMPLATES_DESIGN.md", "UNITY_DESIGN.md")}

HEADING = re.compile(r"^## (" + V + r")(?: \(([^)]*)\))?[ \t]*$", re.M)


def read(root, rel):
    with open(os.path.join(root, rel), encoding="utf-8", newline="") as f:
        return f.read()


def write(root, rel, text):
    with open(os.path.join(root, rel), "w", encoding="utf-8", newline="") as f:
        f.write(text)


def current(root):
    m = re.search(PLACES[0][1], read(root, SOURCE))
    if not m:
        raise SystemExit(f"{SOURCE}: no Version = \"x.y.z\" in it.")
    return m.group(1)


def doc_files(root):
    out = []
    for r in DOC_ROOTS:
        p = os.path.join(root, r)
        if os.path.isfile(p):
            out.append(r)
            continue
        for dp, dns, fns in os.walk(p):
            dns[:] = sorted(d for d in dns if d not in SKIP_DIRS and os.path.relpath(os.path.join(dp, d), root) not in SKIP_PATHS)
            for f in sorted(fns):
                if f.endswith(".md"):
                    out.append(os.path.relpath(os.path.join(dp, f), root))
    return out


def text_files(root):
    out = []
    for dp, dns, fns in os.walk(root):
        dns[:] = sorted(d for d in dns if d not in SKIP_DIRS and os.path.relpath(os.path.join(dp, d), root) not in SKIP_PATHS)
        for f in sorted(fns):
            rel = os.path.relpath(os.path.join(dp, f), root)
            if f.endswith(TEXT) and rel not in SKIP_FILES:
                out.append(rel)
    return out


def newest_heading(text):
    """the newest version's heading of CHANGES.md -> (version, note, match) or None"""
    m = HEADING.search(text)
    return (m.group(1), m.group(2) or "", m) if m else None


def numeric(version):
    return version.split("-")[0]


def newer(a, b):
    """version a is newer than version b, number by number (a label after the numbers is not compared)"""
    pa, pb = [int(x) for x in numeric(a).split(".")], [int(x) for x in numeric(b).split(".")]
    return pa > pb


def feature_minimums(root):
    """[(file, line number, constant, version)] of every feature minimum of the Unity package"""
    out = []
    for dp, dns, fns in os.walk(os.path.join(root, FEATURE_ROOT)):
        dns.sort()
        for f in sorted(fns):
            if not f.endswith(".cs"):
                continue
            rel = os.path.relpath(os.path.join(dp, f), root)
            text = read(root, rel)
            for m in FEATURE_MINIMUM.finditer(text):
                out.append((rel, text.count("\n", 0, m.start()) + 1, m.group(1), m.group(2)))
    return out


def absent_notes(root):
    """the design notes PLACES names that this tree does not hold (the published tree leaves them out)"""
    return sorted({rel for rel, _, _ in PLACES if rel in DESIGN_NOTES and not os.path.isfile(os.path.join(root, rel))})


def check(root, version=None):
    """every place that disagrees -> [(file, line number, what it says)]"""
    version = version or current(root)
    bad = []
    for rel, line, name, v in feature_minimums(root):
        if newer(v, version):
            bad.append((rel, line, f"{name} = \"{v}\" is newer than TubeKit {version}. A feature of the version under "
                                   f"way is named {version}"))
    skipped = absent_notes(root)
    for rel, pat, least in PLACES:
        if rel in skipped:
            continue
        want = numeric(version) if "Assembly" in pat else version
        try:
            text = read(root, rel)
        except OSError:
            bad.append((rel, 0, "the file is missing"))
            continue
        found = list(re.finditer(pat, text, re.M))
        if len(found) < least:
            bad.append((rel, 0, "no line matches " + pat))
        for m in found:
            if m.group(1) != want:
                bad.append((rel, text.count("\n", 0, m.start()) + 1, m.group(0)))
    for rel in doc_files(root):
        text = read(root, rel)
        for pat in DOC_SENTENCES:
            for m in re.finditer(pat, text):
                if m.group(1) != version:
                    bad.append((rel, text.count("\n", 0, m.start()) + 1, m.group(0)))
    try:
        h = newest_heading(read(root, CHANGES))
        if h is None:
            bad.append((CHANGES, 0, "no version heading"))
        elif h[0] != version:
            bad.append((CHANGES, read(root, CHANGES).count("\n", 0, h[2].start()) + 1, h[2].group(0)))
    except OSError:
        bad.append((CHANGES, 0, "the file is missing"))
    return bad


def mention(old):
    """the old version as a word of its own: for 1.2.0, not inside 11.2.0, 1.2.0.0, or 1.2.0-beta"""
    return re.compile(r"(?<![\w.])" + re.escape(old) + r"(?![\w-]|\.\d)")


def plan(root, new):
    """the files to change -> {rel: new text}, and whether the old version was unreleased"""
    old = current(root)
    changes = {}

    def put(rel, text):
        if text != (changes.get(rel) if rel in changes else read(root, rel)):
            changes[rel] = text

    def get(rel):
        return changes[rel] if rel in changes else read(root, rel)

    skipped = absent_notes(root)
    for rel, pat, _ in PLACES:
        if rel in skipped:
            continue
        want = numeric(new) if "Assembly" in pat else new
        put(rel, re.sub(pat, lambda m: m.group(0)[:m.start(1) - m.start(0)] + want + m.group(0)[m.end(1) - m.start(0):],
                        get(rel), flags=re.M))
    for rel in doc_files(root):
        text = get(rel)
        for pat in DOC_SENTENCES:
            text = re.sub(pat, lambda m: m.group(0)[:m.start(1) - m.start(0)] + new + m.group(0)[m.end(1) - m.start(0):], text)
        put(rel, text)

    text = get(CHANGES)
    h = newest_heading(text)
    unreleased = bool(h and h[0] == old and h[1] == "not released yet")
    if h is None:
        raise SystemExit(f"{CHANGES}: no version heading.")
    if unreleased:
        m = h[2]
        put(CHANGES, text[:m.start(1)] + new + text[m.end(1):])
        # never shipped: every other mention moves too
        word = mention(old)
        for rel in text_files(root):
            if rel == CHANGES:
                continue
            try:
                t = get(rel)
            except (OSError, UnicodeDecodeError):
                continue
            put(rel, word.sub(new, t))
    elif h[0] != new:
        m = h[2]
        put(CHANGES, text[:m.start()] + "## " + new + " (not released yet)\n\n" + text[m.start():])
    return changes, old, unreleased


def main(argv=None):
    ap = argparse.ArgumentParser(description="Set TubeKit's version everywhere, or check that every place agrees.")
    ap.add_argument("version", nargs="?", help="the new version, x.y.z or x.y.z-label")
    ap.add_argument("--check", action="store_true", help="list every place that disagrees with TubeKitInfo.Version")
    ap.add_argument("--dry-run", action="store_true", help="say what would change, change nothing")
    ap.add_argument("--root", default=ROOT, help=argparse.SUPPRESS)
    a = ap.parse_args(argv)
    root = os.path.abspath(a.root)
    if a.check == bool(a.version):
        ap.print_usage(sys.stderr)
        print("Give a version, or --check.", file=sys.stderr)
        return 2
    for rel in absent_notes(root):
        print(f"{rel}: not in this tree (a design note the published tree leaves out), so it is skipped.")
    if a.check:
        v = current(root)
        bad = check(root, v)
        for rel, line, what in bad:
            print(f"{rel}:{line}: {what}" if line else f"{rel}: {what}")
        print(f"TubeKit {v}: " + (f"{len(bad)} place(s) disagree." if bad else "every place agrees."))
        return 1 if bad else 0
    if not VERSION_RE.match(a.version):
        print(f"{a.version} is not a version. Write x.y.z, such as 1.0.0.", file=sys.stderr)
        return 2
    changes, old, unreleased = plan(root, a.version)
    if unreleased:
        print(f"TubeKit {old} was never released (docs\\CHANGES.md says so): every mention of it becomes {a.version}.")
    for rel in sorted(changes):
        print(("would change " if a.dry_run else "changed ") + rel)
    if a.dry_run:
        print(f"{len(changes)} file(s) would change. Nothing was written.")
        return 0
    for rel, text in changes.items():
        write(root, rel, text)
    bad = check(root, a.version)
    for rel, line, what in bad:
        print(f"{rel}:{line}: {what}" if line else f"{rel}: {what}")
    print(f"TubeKit {old} -> {a.version}: {len(changes)} file(s) changed, "
          + (f"{len(bad)} place(s) still disagree." if bad else "every place agrees.")
          + " Rebuild TubeKit, then run tests\\test_api.py and tests\\docs\\test_docs.py.")
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
