"""Keeps TubeKit's docs true: the code compiles, the links lead somewhere, the style rules hold, and the reference
matches the code.

    python tests\\docs\\test_docs.py              run every check
    python tests\\docs\\test_docs.py --list       list the code blocks and how each is checked

What it checks:

- Code. Every fenced C# block in README.md and docs\\ (not the design notes, the research notes, or the generated
  docs\\reference) starts with a marker line:
      // compile: file            a whole file, compiled as it is
      // compile: file <group>    files of one group in one doc compile together, as one project
      // compile: page            statements, compiled inside Awake of a plugin, after `var mod = TubeMod.Register(this);`
      // compile: no              shown only, never compiled
  A block without a marker fails. Each compiled block is built with RETUBED's Roslyn against a fresh build of
  TubeKit, the game's managed DLLs, BepInEx, and HarmonyX, with C# 9. An error or a warning fails, named by the doc's
  file and line. A file that uses ModInfo gets the class the template's build makes from tubekit.json, and one that
  calls the template's SelfTests.Add gets the template's own src\\SelfTestMyMod.cs, as a reader's project has both.
  When TubeKit's own sources do not compile at the moment, the examples are compiled against a stub made from the API listing
  instead, the reference check is skipped, and a note says so.
- Links. Every relative Markdown link in README.md and docs\\ leads to a file that exists, and an #anchor to a heading
  of that file.
- Style, on the prose of README.md and docs\\ (outside code): no semicolons, no em or en dashes, no dot separators,
  American spelling of common words, and none of the names that must never appear (in code too).
- The reference. docs\\reference is what tools\\gen_reference.py writes from the fresh build.

The code and reference checks need a RETUBED folder that has been set up once with mods on:
    TUBEKIT_RETUBED   the RETUBED folder
Without it they are skipped. The link and style checks always run. Nothing here runs the game.
"""
import concurrent.futures
import os
import re
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
DOCS = os.path.join(ROOT, "docs")
sys.path.insert(0, os.path.join(ROOT, "tools"))
import build  # noqa: E402
import gen_reference  # noqa: E402

# docs another owner writes, or that are generated: links checked, nothing else
NOT_OURS = ("DESIGN.md",)
SKIP_DIRS = ("research",)
GENERATED = ("reference",)

# link targets another agent is writing now. Each must exist before a release.
PENDING_TARGETS = set()

# never in any doc, prose or code
BANNED = [
    (r"(?i)\bfmod\b", "a vendor name"),
    (r"(?i)\batmoky\b", "a vendor name"),
    (r"(?i)\bdotween\b", "a vendor name"),
    (r"(?i)\bI2 ?Localization\b", "a vendor name"),
    (r"(?i)\btechnie\b", "a vendor name"),
    (r"(?i)\bbrewedink\b", "a vendor name"),
    (r"(?i)\boculus\b", "a vendor name"),
    (r"(?i)C:\\Users\\(?!<)", "a local user path"),
]

BRITISH = ["colour", "behaviour", "favour", "honour", "licence", "organise", "recognise", "realise", "analyse",
           "centre", "metre", "grey", "catalogue", "initialise", "optimise", "customise", "artefact", "travelled",
           "cancelled", "modelling", "labelled"]
# names of Unity and game types and API members keep their own spelling
BRITISH_OK = re.compile(r"MonoBehaviour|ItemMode\.Inert|behaviours?\b(?= of TubeKit's)|Grey[Dd]ogs?\b")

MARKER = re.compile(r"^\s*//\s*compile:\s*(file|page|no)\b\s*(\S*)")
FENCE = re.compile(r"^(\s*)(`{3,}|~{3,})\s*([\w#+.-]*)")


def retubed():
    return os.environ.get("TUBEKIT_RETUBED")


def read(path):
    with open(path, encoding="utf-8") as f:
        return f.read()


# ---- the files ---------------------------------------------------------------------------------------------------

def doc_files(include_generated=True):
    out = [os.path.join(ROOT, "README.md")]
    for dirpath, dirs, files in os.walk(DOCS):
        rel = os.path.relpath(dirpath, DOCS)
        top = rel.split(os.sep)[0]
        if top in SKIP_DIRS:
            dirs[:] = []
            continue
        if top in GENERATED and not include_generated:
            continue
        dirs.sort()
        out += [os.path.join(dirpath, f) for f in sorted(files) if f.endswith(".md")]
    return out


def is_ours(path):
    rel = os.path.relpath(path, DOCS).split(os.sep)
    return not (rel[0] in GENERATED or os.path.basename(path) in NOT_OURS)


def rel(path):
    return os.path.relpath(path, ROOT)


def blocks(path):
    """[(language, first line number of the content, lines)] of the fenced blocks"""
    out, lines = [], read(path).split("\n")
    i = 0
    while i < len(lines):
        m = FENCE.match(lines[i])
        if m:
            fence, lang, start = m.group(2), m.group(3).lower(), i + 1
            j = start
            while j < len(lines) and not lines[j].strip().startswith(fence):
                j += 1
            out.append((lang, start + 1, lines[start:j]))
            i = j + 1
        else:
            i += 1
    return out


def prose(path):
    """[(line number, text)] outside fenced blocks and HTML comments, with inline code, link targets, and URLs taken out"""
    out, in_fence, fence = [], False, ""
    text = re.sub(r"<!--.*?-->", lambda m: "\n" * m.group(0).count("\n"), read(path), flags=re.S)
    for n, ln in enumerate(text.split("\n"), 1):
        m = FENCE.match(ln)
        if in_fence:
            if ln.strip().startswith(fence):
                in_fence = False
            continue
        if m:
            in_fence, fence = True, m.group(2)
            continue
        ln = re.sub(r"``.+?``|`[^`]*`", "", ln)
        ln = re.sub(r"\]\([^)]*\)", "]", ln)
        ln = re.sub(r"https?://\S+", "", ln)
        out.append((n, ln))
    return out


# ---- code --------------------------------------------------------------------------------------------------------

PAGE_USINGS = ["System", "System.Collections", "System.Collections.Generic", "System.IO", "System.Linq", "BepInEx",
               "BepInEx.Configuration", "HarmonyLib", "TubeKit", "UnityEngine"]
MODINFO = ('internal static class ModInfo\n{\n    public const string Guid = "yourname.docexample";\n'
           '    public const string Name = "Doc Example";\n    public const string Version = "1.0.0";\n'
           '    public const string Author = "yourname";\n    public const string TubeKit = "1.0.0";\n'
           '#if RELEASE\n    public const bool Release = true;\n#else\n    public const bool Release = false;\n#endif\n}\n')
# the same members as obj\ModInfo.cs, which tools\tk\modbuild.py writes from tubekit.json
TEMPLATE_SELFTEST = os.path.join(ROOT, "template", "src", "SelfTestMyMod.cs")
# the template's self-test, which a page's whole src\MyMod.cs calls with SelfTests.Add(Mod)


def compile_units():
    """[(name, [(file name, source)], [(doc, line)])] for every block marked to compile, and [problem] for unmarked ones"""
    units, problems = [], []
    for path in doc_files(include_generated=False):
        if not is_ours(path):
            continue
        groups = {}
        n = 0
        for lang, line, body in blocks(path):
            if lang not in ("csharp", "cs", "c#"):
                continue
            first = next((ln for ln in body if ln.strip()), "")
            m = MARKER.match(first)
            if not m:
                problems.append(f"{rel(path)}:{line}: a C# block without a '// compile:' marker")
                continue
            kind, group = m.group(1), m.group(2)
            if kind == "no":
                continue
            n += 1
            doc = rel(path).replace("\\", "/")
            src_path = os.path.abspath(path)
            if kind == "page":
                code = "".join(f"using {u};\n" for u in PAGE_USINGS)
                code += (f'[BepInPlugin("docs.snippet{n}", "Snippet {n}", "1.0.0")]\n'
                         f'[BepInDependency(TubeKitInfo.Guid, "1.0.0")]\n'
                         f"public class DocSnippet{n} : BaseUnityPlugin\n{{\n    void Awake()\n    {{\n"
                         "        var mod = TubeMod.Register(this);\n"
                         f'#line {line} "{src_path}"\n' + "\n".join(body) + "\n#line default\n    }\n}\n")
                units.append((f"{doc}:{line}", [(f"snippet{n}.cs", code)], [(doc, line)]))
            else:
                code = f'#line {line} "{src_path}"\n' + "\n".join(body) + "\n"
                if group:
                    key = (doc, group)
                    if key not in groups:
                        groups[key] = (f"{doc} ({group})", [], [])
                        units.append(groups[key])
                    groups[key][1].append((f"file{n}.cs", code))
                    groups[key][2].append((doc, line))
                else:
                    units.append((f"{doc}:{line}", [(f"file{n}.cs", code)], [(doc, line)]))
    for name, files, where in units:
        if any(re.search(r"\bModInfo\.", src) for _, src in files) and not any("class ModInfo" in s for _, s in files):
            files.append(("ModInfo.cs", MODINFO))
        # a whole src\MyMod.cs of the template, as a page shows it: the project beside it has the template's self-test
        if any(re.search(r"\bSelfTests\.Add\(", src) for _, src in files) and not any("class SelfTests" in s for _, s in files):
            files.append(("SelfTestMyMod.cs", read(TEMPLATE_SELFTEST)))
    return units, problems


def stub_source():
    """C# for an assembly with TubeKit's public API as tests\\api\\TubeKit.api.txt lists it, and no bodies. Used when
    TubeKit's own sources do not compile at the moment (modules are written in parallel), so the examples are still
    checked against the API they promise."""
    types = gen_reference.read_listing(gen_reference.LISTING)
    enums = {t for t, i in types.items() if i["decl"].startswith("enum")}

    def default(p):
        m = re.match(r"^(.*?)([\w.<>?\[\], ]+?) (\w+) = (-?\d+)$", p)
        if m and m.group(2).replace("TubeKit.", "") in enums:
            return f"{m.group(1)}{m.group(2)} {m.group(3)} = ({m.group(2)}){m.group(4)}"
        return p

    def member(m):
        st = "static " if m.static and "const" not in m.raw else ""
        if m.kind == "value":
            return f"    {m.raw},"
        if m.kind == "field":
            decl = m.raw if m.raw.startswith("public") else "public " + m.raw
            return f"    {decl}{' = null' if 'readonly' in decl and '=' not in decl else ''};"
        if m.kind == "property":
            acc = "{ get { throw null; } set { } }" if "set" in m.access else "{ get { throw null; } }"
            return f"    public {st}{m.rtype} {m.name} {acc}"
        if m.kind == "event":
            return f"    public {st}event {m.rtype} {m.name};"
        params = ", ".join(default(p) for p in m.params)
        if m.kind == "ctor":
            return f"    public {m.name.split('.')[-1]}({params}) {{ }}"
        gen, cons = "", ""
        if m.generics:
            gen = "<" + ", ".join(m.generics) + ">"
            cons = " where T : struct, System.Enum" if "ConfigEntry<T>" in params else " where T : UnityEngine.Object"
        over = "override " if m.raw.startswith("virtual ") else ""
        return f"    public {st}{over}{m.rtype} {m.name}{gen}({params}){cons} {{ throw null; }}"

    def emit(t):
        info, name = types[t], t.split(".")[-1]
        if info["decl"].startswith("enum"):
            vals = sorted(info["members"], key=lambda m: int(m.raw.split(" = ")[1]))
            return [f"public enum {name} {{"] + [member(m) for m in vals] + ["}"]
        kw = re.match(r"^((?:sealed |static |abstract )*)class(.*)$", info["decl"])
        out = [f"public {kw.group(1)}class {name}{kw.group(2)} {{"]
        if not kw.group(1).startswith("static") and not any(m.kind == "ctor" for m in info["members"]):
            out.append(f"    internal {name}() {{ }}")
        out += [member(m) for m in info["members"]]
        for n in types:
            if n.startswith(t + ".") and n.count(".") == t.count(".") + 1:
                out += ["    " + ln for ln in emit(n)]
        return out + ["}"]

    src = ["namespace TubeKit {"]
    for t in types:
        if "." not in t:
            src += emit(t)
    return "\n".join(src + ["}"]) + "\n"


def compile_all(r, work):
    """builds TubeKit into work, then every unit. Returns (xml path or None, [failure text], unit count, note)"""
    t = dict(game=os.path.join(r, "recompdata", "game"), bepinex=os.path.join(r, "recompdata", "mods", "BepInEx"),
             roslyn=os.path.join(r, "app", "tools", "roslyn"), dotnet=os.path.join(r, "app", "dotnet", "dotnet.exe"))
    csc = build.find_csc(t["roslyn"])
    refs = build.references(t["game"], t["bepinex"])
    dll, xml = os.path.join(work, "TubeKit.dll"), os.path.join(work, "TubeKit.xml")
    ok, errs, warns, text = build.compile_dll(refs, build.sources(), dll, csc, t["dotnet"], doc=xml)
    note = None
    if not ok:
        # TubeKit's own sources are broken right now: check the examples against the promised API instead
        note = "TubeKit does not compile now (" + (errs[0] if errs else "no output") + "). The examples were checked " \
               "against a stub of tests\\api\\TubeKit.api.txt, and the reference was not checked."
        stub = os.path.join(work, "TubeKitStub.cs")
        with open(stub, "w", encoding="utf-8") as f:
            f.write(stub_source())
        xml = None
        ok, errs, warns, text = build.compile_dll(refs, [stub], dll, csc, t["dotnet"], extra=["-nowarn:CS0067"])
        if not ok:
            raise AssertionError("neither TubeKit nor the stub of its API listing compiles:\n" + "\n".join(errs[:10]))
    units, problems = compile_units()
    failures = list(problems)

    def one(i_unit):
        i, (name, files, where) = i_unit
        d = os.path.join(work, f"unit{i}")
        os.makedirs(d, exist_ok=True)
        paths = []
        for fn, src in files:
            p = os.path.join(d, fn)
            with open(p, "w", encoding="utf-8") as f:
                f.write(src)
            paths.append(p)
        ok, errs, warns, text = build.compile_dll(refs + [dll], paths, os.path.join(d, f"DocExample{i}.dll"), csc,
                                                  t["dotnet"], extra=["-nowarn:CS1591"])
        bad = errs + warns
        if ok and not bad:
            return None
        lines = [ln.strip() for ln in (bad or text.splitlines())][:12]
        return f"{name}:\n    " + "\n    ".join(lines)

    with concurrent.futures.ThreadPoolExecutor(max_workers=4) as ex:
        for res in ex.map(one, enumerate(units)):
            if res:
                failures.append(res)
    return xml, failures, len(units), note


# ---- links -------------------------------------------------------------------------------------------------------

def anchors_of(path):
    a = gen_reference.Anchors()
    out = set()
    in_fence, fence = False, ""
    for ln in read(path).split("\n"):
        m = FENCE.match(ln)
        if in_fence:
            if ln.strip().startswith(fence):
                in_fence = False
            continue
        if m:
            in_fence, fence = True, m.group(2)
            continue
        h = re.match(r"^#{1,6}\s+(.*?)\s*#*\s*$", ln)
        if h:
            text = re.sub(r"\[([^\]]*)\]\([^)]*\)", r"\1", h.group(1)).replace("`", "")
            out.add(a.add(text))
    return out


def link_problems():
    problems = []
    cache = {}
    for path in doc_files():
        for n, ln in prose_with_links(path):
            for target in re.findall(r"\]\(([^)\s]+)\)", ln):
                if re.match(r"^[a-z]+:", target) or target.startswith("mailto:"):
                    continue
                file_part, _, anchor = target.partition("#")
                dest = os.path.normpath(os.path.join(os.path.dirname(path), file_part)) if file_part else path
                if os.path.normcase(dest) in PENDING_TARGETS:
                    continue
                if not os.path.exists(dest):
                    problems.append(f"{rel(path)}:{n}: {target}: no such file")
                    continue
                if anchor and dest.endswith(".md"):
                    if dest not in cache:
                        cache[dest] = anchors_of(dest)
                    if anchor not in cache[dest]:
                        problems.append(f"{rel(path)}:{n}: {target}: no heading with that anchor")
    return problems


def prose_with_links(path):
    """lines outside fenced blocks, with inline code taken out, links kept"""
    out, in_fence, fence = [], False, ""
    for n, ln in enumerate(read(path).split("\n"), 1):
        m = FENCE.match(ln)
        if in_fence:
            if ln.strip().startswith(fence):
                in_fence = False
            continue
        if m:
            in_fence, fence = True, m.group(2)
            continue
        out.append((n, re.sub(r"`[^`]*`", "", ln)))
    return out


# ---- style -------------------------------------------------------------------------------------------------------

def style_problems():
    problems = []
    for path in doc_files():
        if os.path.basename(path) in NOT_OURS:
            continue
        text = read(path)
        for pat, what in BANNED:
            for m in re.finditer(pat, text):
                n = text.count("\n", 0, m.start()) + 1
                problems.append(f"{rel(path)}:{n}: {what}: '{m.group(0)}'")
        if not is_ours(path):
            continue
        for n, ln in prose(path):
            if ";" in ln:
                problems.append(f"{rel(path)}:{n}: a semicolon in prose")
            if "\u2014" in ln or "\u2013" in ln or " -- " in ln:
                problems.append(f"{rel(path)}:{n}: a dash as punctuation")
            if "\u00b7" in ln or " \u2022 " in ln:
                problems.append(f"{rel(path)}:{n}: a dot separator")
            clean = BRITISH_OK.sub("", ln)
            for w in BRITISH:
                if re.search(r"(?i)\b" + w, clean):
                    problems.append(f"{rel(path)}:{n}: British spelling '{w}'")
    return problems


# ---- the tests ---------------------------------------------------------------------------------------------------

class DocsStaticTest(unittest.TestCase):
    def test_links(self):
        p = link_problems()
        self.assertEqual(p, [], "dead links:\n" + "\n".join(p))

    def test_style(self):
        p = style_problems()
        self.assertEqual(p, [], "style:\n" + "\n".join(p))

    def test_markers(self):
        _, p = compile_units()
        self.assertEqual(p, [], "\n".join(p))

    def test_level_checks_word_for_word(self):
        """docs\\weenies\\level-checks.md quotes every level check of TubeKit for Unity once, as the code words it"""
        sys.path.insert(0, HERE)
        import level_messages
        lacks, extra, twice = level_messages.missing()
        self.assertEqual(lacks, [], "level-checks.md lacks these messages (python tests\\docs\\level_messages.py --missing):\n"
                         + "\n".join(lacks))
        self.assertEqual(extra, [], "level-checks.md quotes messages TubeKit for Unity does not give:\n" + "\n".join(extra))
        self.assertEqual(twice, [], "level-checks.md quotes these twice:\n" + "\n".join(twice))

    def test_level_messages_reader(self):
        """the reader of the level checks' messages: literals kept, what the code fills in as ..., choices each"""
        sys.path.insert(0, HERE)
        import level_messages as L
        self.assertEqual(L.templates('"The level has " + n + " lights. Keep " + k + ".", level'), ["The level has ... lights. Keep ...."])
        self.assertEqual(L.templates('who + " sends " + (a ? "no signal." : "\\"" + s + "\\", a bad name."), t'),
                         ["... sends no signal.", '... sends "...", a bad name.'])
        self.assertEqual(L.templates('$"The material {m.name} uses {(b == 1 ? "Premultiply" : "Multiply")} blending."'),
                         ["The material ... uses ... blending."])
        self.assertEqual(L.templates('"The spawn " + (x?.name ?? "none") + " stands here."'), ["The spawn ... stands here."])
        page = "## A\n\n| `The level has ... lights.` | Error | Do. |\n- `The game's check:` A warning.\n"
        self.assertEqual(L.page_messages(page), [("A", "The level has ... lights."), ("A", "The game's check:")])


@unittest.skipUnless(retubed(), "set TUBEKIT_RETUBED to a RETUBED folder")
class DocsCompileTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.work = tempfile.mkdtemp(prefix="tubekit_docs_")
        cls.xml, cls.failures, cls.count, cls.note = compile_all(retubed(), cls.work)
        if cls.note:
            print("\n" + cls.note, file=sys.stderr)

    def test_examples_compile(self):
        self.assertGreater(self.count, 0)
        self.assertEqual(self.failures, [], f"{len(self.failures)} of {self.count} examples fail:\n" + "\n".join(self.failures))

    def test_reference_current(self):
        if self.xml is None:
            self.skipTest(self.note)
        pages, missing, _ = gen_reference.build(self.xml)
        self.assertEqual(missing, [], "public members without doc comments:\n" + "\n".join(missing))
        out = os.path.join(DOCS, "reference")
        stale = [n for n, t in pages.items()
                 if not os.path.isfile(os.path.join(out, n)) or read(os.path.join(out, n)) != t]
        self.assertEqual(stale, [], "docs\\reference is out of date. Run python tools\\gen_reference.py --xml "
                                    "<TubeKit.xml of a fresh build>. Stale: " + ", ".join(stale))


def main():
    if "--list" in sys.argv:
        units, problems = compile_units()
        for name, files, where in units:
            print(f"{name}: {len(files)} file(s)")
        for p in problems:
            print(p)
        print(f"{len(units)} compile units, {len(problems)} unmarked blocks")
        return 0
    unittest.main(argv=[sys.argv[0]] + sys.argv[1:], verbosity=2)


if __name__ == "__main__":
    sys.exit(main())
