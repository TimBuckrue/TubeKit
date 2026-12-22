"""Checks TubeKit 4 Weenies (docs\\weenies) as a whole: the index lists every page once, a page not written yet is
marked so and linked from nowhere, every link and anchor leads somewhere, every picture a page shows exists and is a
shot of tools\\docs\\shots.json for that page, every shot is used, the pictures keep to the size rule, tutorial pages
have the fixed parts, and the prose keeps the rules tests\\docs\\test_docs.py does not already check.

    python tools\\docs\\check_weenies.py              problems, then a count. Exit 1 when there is an error
    python tools\\docs\\check_weenies.py --release    placeholders and warnings are errors too

The index (docs\\weenies\\README.md) marks each page with an HTML comment in its row, which the reader never sees:

    | [Install everything](start-install.md) <!-- page: start-install.md --> | Get RETUBED, TubeKit, and Unity ready. |
    | Install everything (not written yet) <!-- page: start-install.md --> | Get RETUBED, TubeKit, and Unity ready. |

A written page's row links it. A page not written yet has no file and its row says "(not written yet)". Files whose
names start with an underscore (the template and the style guide) are for writers, and need no row.

A tutorial page starts with <!-- kind: tutorial --> and has these headings, in order: What you will make, What you
need, Steps, Check it worked, If it did not work, Next.

The "I want to..." table names pages again with <!-- find: page.md -->, held to the same rule as the rows.

A step points at a numbered callout as "(2 in the picture)": the number must be one of the last picture's callouts.

A callout's border and badge must not lie on text or detail of the picture (annotate.py covers), measured on the raw
captures in tests\\_out\\docshots\\raw when they are there.

Pillow is needed for the picture checks: RETUBED's Python has it. Without Pillow they are skipped with a note.
"""
import argparse
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
WEENIES = os.path.join(ROOT, "docs", "weenies")
SHOTS = os.path.join(HERE, "shots.json")
INDEX = "README.md"

PAGE_NAME = re.compile(r"^[a-z0-9]+(-[a-z0-9]+)*\.md$")
ROW = re.compile(r"<!--\s*page:\s*(\S+)\s*-->")
FIND = re.compile(r"<!--\s*find:\s*(\S+)\s*-->")
FENCE = re.compile(r"^(\s*)(`{3,}|~{3,})")
LINK = re.compile(r"(!?)\[([^\]]*)\]\(([^)\s]+)\)")
TUTORIAL_HEADINGS = ["What you will make", "What you need", "Steps", "Check it worked", "If it did not work", "Next"]
FILLER = [r"\bsimply\b", r"\beasily\b", r"\bobviously\b", r"\bof course\b", r"\blet's\b", r"\bawesome\b",
          r"\bdon't worry\b", r"\bpiece of cake\b", r"\bjust\b"]
BAD_ALT = {"", "image", "picture", "screenshot", "img"}
MAX_WIDTH = 1200
MAX_KB = 400
WARN_KB = 250
CALLOUT = re.compile(r"\((\d+) in the picture\)")


class Report:
    def __init__(self):
        self.errors, self.warnings, self.notes = [], [], []

    def error(self, where, text):
        self.errors.append(f"{where}: {text}")

    def warn(self, where, text):
        self.warnings.append(f"{where}: {text}")


def read(path):
    with open(path, encoding="utf-8") as f:
        return f.read()


def lines_outside_code(text):
    """[(line number, line)] outside fenced blocks, HTML comments blanked, inline code taken out"""
    text = re.sub(r"<!--.*?-->", lambda m: " " * len(m.group(0)) if "\n" not in m.group(0)
                  else "\n" * m.group(0).count("\n"), text, flags=re.S)
    out, fence = [], None
    for n, ln in enumerate(text.split("\n"), 1):
        m = FENCE.match(ln)
        if fence:
            if ln.strip().startswith(fence):
                fence = None
            continue
        if m:
            fence = m.group(2)
            continue
        out.append((n, re.sub(r"``.+?``|`[^`]*`", "", ln)))
    return out


def slug(text, seen):
    """GitHub's anchor of a heading"""
    s = re.sub(r"\[([^\]]*)\]\([^)]*\)", r"\1", text).replace("`", "").strip().lower()
    s = re.sub(r"[^\w\- ]", "", s).replace(" ", "-")
    if s in seen:
        seen[s] += 1
        return f"{s}-{seen[s]}"
    seen[s] = 0
    return s


def headings(text):
    out = []
    for _, ln in lines_outside_code(text):
        m = re.match(r"^(#{1,6})\s+(.*?)\s*#*\s*$", ln)
        if m:
            out.append((len(m.group(1)), m.group(2)))
    return out


def anchors(path, cache={}):
    if path not in cache:
        seen = {}
        cache[path] = {slug(t, seen) for _, t in headings(read(path))}
    return cache[path]


# ---- the index ---------------------------------------------------------------------------------------------------

def read_index(root, rep):
    """{page file: {'written': bool, 'line': n}} from the index's rows"""
    path = os.path.join(root, INDEX)
    if not os.path.isfile(path):
        rep.error(INDEX, "the index is missing")
        return {}
    pages = {}
    for n, ln in enumerate(read(path).split("\n"), 1):
        m = ROW.search(ln)
        if not m:
            continue
        name = m.group(1)
        where = f"{INDEX}:{n}"
        if not PAGE_NAME.match(name):
            rep.error(where, f"'{name}': a page's name is lower case words with hyphens, ending .md, in this folder")
            continue
        if name in pages:
            rep.error(where, f"'{name}' has a row already, at line {pages[name]['line']}")
            continue
        exists = os.path.isfile(os.path.join(root, name))
        first_cell = ln.split("|")[1] if ln.count("|") >= 2 else ln
        linked = re.search(r"\]\(" + re.escape(name) + r"(#[^)]*)?\)", first_cell) is not None
        todo = "(not written yet)" in first_cell
        if exists and not linked:
            rep.error(where, f"{name} is written: its row must link it, and lose '(not written yet)'")
        if exists and todo:
            rep.error(where, f"{name} is written but its row says not written yet")
        if not exists and linked:
            rep.error(where, f"{name} does not exist yet: its row must say '(not written yet)' and not link it")
        if not exists and not todo:
            rep.error(where, f"{name} does not exist: mark its row '(not written yet)'")
        pages[name] = {"written": exists, "line": n}
    # the finder's rows name a page again, with <!-- find: page.md -->: linked once written, marked until then
    for n, ln in enumerate(read(path).split("\n"), 1):
        for name in FIND.findall(ln):
            where = f"{INDEX}:{n}"
            if name not in pages:
                rep.error(where, f"the finder names {name}, which has no row in the index")
                continue
            linked = re.search(r"\]\(" + re.escape(name) + r"(#[^)]*)?\)", ln) is not None
            if pages[name]["written"] and not linked:
                rep.error(where, f"{name} is written: the finder's row must link it")
            if not pages[name]["written"] and (linked or "(not written yet)" not in ln):
                rep.error(where, f"{name} is not written yet: the finder's row must say so and not link it")
    for f in sorted(os.listdir(root)):
        if f.endswith(".md") and f != INDEX and not f.startswith("_") and f not in pages:
            rep.error(f, "a page the index does not list. Add its row, so it is one click from the index")
    return pages


# ---- pages -------------------------------------------------------------------------------------------------------

def check_page(root, name, pages, shots, rep, pictures):
    """links, pictures, structure, and prose of one page. pictures collects (page, shot id)"""
    path = os.path.join(root, name)
    text = read(path)
    rel = os.path.relpath(path, ROOT).replace("\\", "/")
    last_callouts = None
    generated = text.startswith("<!-- Generated by tools\\docs\\gen_weenies_ref.py")
    for n, ln in lines_outside_code(text):
        where = f"{rel}:{n}"
        for bang, alt, target in LINK.findall(ln):
            if re.match(r"^[a-z]+:", target):
                continue
            file_part, _, anchor = target.partition("#")
            dest = os.path.normpath(os.path.join(root, file_part)) if file_part else path
            if bang:
                last_callouts = check_picture(root, name, alt, file_part, dest, shots, rep, where, pictures)
                continue
            if os.path.dirname(dest) == os.path.normpath(root) and dest.endswith(".md"):
                base = os.path.basename(dest)
                if base in pages and not pages[base]["written"] and name != INDEX:
                    rep.error(where, f"links to {base}, which is not written yet. Link it once it is")
                    continue
            if not os.path.exists(dest):
                rep.error(where, f"{target}: no such file")
                continue
            if anchor and dest.endswith(".md") and anchor not in anchors(dest):
                rep.error(where, f"{target}: no heading with that anchor")
        for m in CALLOUT.finditer(ln):
            k = int(m.group(1))
            if last_callouts is None:
                rep.error(where, f"'({k} in the picture)' comes before any picture")
            elif k not in last_callouts:
                rep.error(where, f"'({k} in the picture)': the picture above has callouts {sorted(last_callouts) or 'none'}")
        prose = re.sub(r"\]\([^)]*\)", "]", ln)
        prose = re.sub(r"https?://\S+", "", prose)
        if "!" in re.sub(r"!\[", "[", prose):
            rep.error(where, "an exclamation mark")
        # a generated reference page quotes the code's own tooltips (tools\docs\gen_weenies_ref.py), where "just" means
        # "directly": the code's words are checked where they are written
        for pat in [] if generated else FILLER:
            if re.search(pat, prose, re.I):
                rep.error(where, f"filler: '{re.search(pat, prose, re.I).group(0)}'")
    if name.startswith("_") or name == INDEX:
        return
    if re.search(r"<!--\s*kind:\s*tutorial\s*-->", text):
        found = [t for lvl, t in headings(text) if lvl == 2]
        want = iter(TUTORIAL_HEADINGS)
        pos = [t for t in found if t in TUTORIAL_HEADINGS]
        if pos != TUTORIAL_HEADINGS:
            missing = [h for h in TUTORIAL_HEADINGS if h not in found]
            rep.error(rel, "a tutorial needs the headings " + ", ".join(TUTORIAL_HEADINGS) + " in that order"
                      + (". Missing: " + ", ".join(missing) if missing else ". They are out of order"))
        del want
    if not text.lstrip().startswith(("#", "<!--")):
        rep.error(rel, "a page starts with its title, a '# ' heading")


def check_picture(root, page, alt, file_part, dest, shots, rep, where, pictures):
    """checks one picture reference -> the callout numbers of its shot (a set)"""
    if alt.strip().lower() in BAD_ALT:
        rep.error(where, "a picture needs alt text that says what it shows")
    if not file_part.startswith("img/"):
        rep.error(where, f"{file_part}: pictures live in img/ beside the pages")
    shot_id, ext = os.path.splitext(os.path.basename(file_part))
    shot = shots.get(shot_id)
    if shot is None:
        rep.error(where, f"{file_part}: no shot '{shot_id}' in tools\\docs\\shots.json")
        return set()
    pictures.add((page, shot_id))
    if page not in shot.get("pages", []):
        rep.error(where, f"shot '{shot_id}' does not list {page} in its pages")
    fmt = shot.get("format", "jpg" if shot.get("kind") == "game" else "png")
    if ext.lstrip(".") != fmt:
        rep.error(where, f"{file_part}: shot '{shot_id}' is a .{fmt}")
    if not os.path.isfile(dest):
        rep.error(where, f"{file_part}: no such picture. Take it, or run tools\\docs\\shots.py placeholders")
    # the callouts placed, and those only described so far (a shot's "callouts" before its first capture)
    placed = {m["n"] for m in shot.get("annotate", {}).get("marks", []) if m.get("n")}
    return placed | set(range(1, len(shot.get("callouts", [])) + 1))


def check_images(root, shots, rep, release):
    img = os.path.join(root, "img")
    try:
        from PIL import Image
        import annotate
    except ImportError:
        rep.notes.append("Pillow is not in this Python: the pictures' sizes and placeholders were not checked")
        Image = None
    if not os.path.isdir(img):
        return
    for f in sorted(os.listdir(img)):
        p = os.path.join(img, f)
        where = "docs/weenies/img/" + f
        sid = os.path.splitext(f)[0]
        if sid not in shots:
            rep.error(where, "a picture of no shot in tools\\docs\\shots.json")
        kb = os.path.getsize(p) / 1024
        if kb > MAX_KB:
            rep.error(where, f"{kb:.0f} KB, above {MAX_KB} KB: crop it, or make a game picture a .jpg")
        elif kb > WARN_KB:
            rep.warn(where, f"{kb:.0f} KB, above {WARN_KB} KB")
        if Image is None:
            continue
        try:
            with Image.open(p) as im:
                w = im.size[0]
        except OSError:
            rep.error(where, "not a picture Pillow can read")
            continue
        if w > MAX_WIDTH:
            rep.error(where, f"{w} px wide, above {MAX_WIDTH}")
        if annotate.is_placeholder(p):
            (rep.error if release else rep.warn)(where, "a placeholder: the picture is not taken yet")


# ---- shots -------------------------------------------------------------------------------------------------------

def load_shots(path, rep):
    if not os.path.isfile(path):
        rep.error("tools/docs/shots.json", "missing")
        return {}
    try:
        data = json.loads(read(path))
    except ValueError as e:
        rep.error("tools/docs/shots.json", f"not JSON: {e}")
        return {}
    out = {}
    for i, s in enumerate(data.get("shots", [])):
        where = f"tools/docs/shots.json shot {i + 1}"
        sid = s.get("id", "")
        if not re.match(r"^[a-z0-9]+(-[a-z0-9]+)*$", sid):
            rep.error(where, f"id '{sid}': lower case words with hyphens")
            continue
        if sid in out:
            rep.error(where, f"id '{sid}' is used twice")
        if s.get("kind") not in ("unity", "game", "launcher"):
            rep.error(sid, "kind must be unity, game, or launcher")
        if not s.get("pages"):
            rep.error(sid, "names no page")
        try:
            import annotate
            for p in annotate.problems(s.get("annotate", {})):
                rep.error(sid, "annotate: " + p)
        except ImportError:
            pass
        out[sid] = s
    return out


def check_shots(shots, pages, pictures, rep):
    used = {sid for _, sid in pictures}
    for sid, s in shots.items():
        for p in s.get("pages", []):
            if p not in pages:
                rep.error(sid, f"names {p}, which the index does not list")
        written = [p for p in s.get("pages", []) if p in pages and pages[p]["written"]]
        for p in written:
            if (p, sid) not in pictures:
                rep.error(sid, f"{p} is written but does not show this shot. Show it, or take the page out of its pages")
        if not written and sid not in used:
            continue                                    # its pages are not written yet
        if sid not in used:
            rep.error(sid, "used by no page")


RAW = os.path.join(ROOT, "tests", "_out", "docshots", "raw")


def check_covers(shots, rep, raw=None):
    """each mark's border and badge on the picture as captured (tools\\docs\\annotate.py covers): a warning (an error with
    --release) where one lies on text or detail, so a callout never hides what a page names. Needs the raw captures
    (tests\\_out\\docshots\\raw, left by shots.py): a shot without one is passed over, with a note"""
    raw = raw or RAW
    try:
        from PIL import Image
        import annotate
    except ImportError:
        return
    missing = 0
    for sid, s in shots.items():
        spec = s.get("annotate") or {}
        if not spec.get("marks"):
            continue
        pic = os.path.join(raw, sid + ".png")
        if not os.path.isfile(pic):
            missing += 1
            continue
        side = os.path.join(raw, sid + ".json")
        sidecar = None
        if os.path.isfile(side):
            try:
                sidecar = json.loads(read(side))
            except ValueError:
                sidecar = None
        try:
            with Image.open(pic) as im:
                found = annotate.covers(im, spec, sidecar)
        except (OSError, annotate.SpecError) as e:
            rep.warn(sid, f"its callouts could not be measured: {e}")
            continue
        for name, what, share in found:
            rep.warn(sid, f"callout {name}: its {what} lies on text or detail ({share:.0%} of a piece of what it "
                          "covers). Move the mark, or say what it lies on and why that is right in its \"covers\"")
    if missing:
        rep.notes.append(f"{missing} shot(s) with callouts have no raw capture in {os.path.relpath(raw, ROOT)}: what their "
                         "callouts cover was not measured")


def check(root=WEENIES, shots_path=SHOTS, release=False, raw=None):
    rep = Report()
    sys.path.insert(0, HERE)
    shots = load_shots(shots_path, rep)
    pages = read_index(root, rep)
    pictures = set()
    for f in sorted(os.listdir(root)) if os.path.isdir(root) else []:
        if f.endswith(".md"):
            check_page(root, f, pages, shots, rep, pictures)
    check_shots(shots, pages, pictures, rep)
    check_images(root, shots, rep, release)
    check_covers(shots, rep, raw)
    if release:
        rep.errors += rep.warnings
        rep.warnings = []
        for name, info in pages.items():
            if not info["written"]:
                rep.error(name, "not written yet")
    return rep, pages, shots


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--release", action="store_true", help="placeholders, warnings, and unwritten pages are errors")
    ap.add_argument("--root", default=WEENIES)
    ap.add_argument("--shots", default=SHOTS)
    a = ap.parse_args(argv)
    rep, pages, shots = check(a.root, a.shots, a.release)
    for p in rep.errors:
        print("error:", p)
    for p in rep.warnings:
        print("warning:", p)
    for p in rep.notes:
        print("note:", p)
    written = sum(1 for i in pages.values() if i["written"])
    print(f"{written} of {len(pages)} pages written, {len(shots)} shots, "
          f"{len(rep.errors)} errors, {len(rep.warnings)} warnings")
    return 1 if rep.errors else 0


if __name__ == "__main__":
    sys.exit(main())
