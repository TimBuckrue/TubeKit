"""A mod project: a folder with tubekit.json, the one place for the mod's name, GUID, author, and version.

    {
      "guid": "yourname.mymod",          the plugin GUID. Never change it after a release
      "name": "My Mod",                  shown on the Mods page and in the log
      "version": "1.0.0",                x.y.z
      "author": "yourname",              the DLL's author, shown on the Mods page
      "namespace": "yourname",           optional: the zip's first part and its plugins folder, Namespace-Name-Version,
                                         letters, digits, and underscores (a team's name, such as "H3VR2"). Default: the
                                         author
      "description": "What it does.",
      "retubed": "C:\\RETUBED",          the RETUBED folder to build against and install into
      "tubekit": "0.1.0",                the oldest TubeKit the mod works with
      "assembly": "MyMod",               the DLL's name (default: the name without spaces)
      "package": {"name": "My_Mod", "files": ["README.md", "LICENSE"]},   files for the zip only, in their folders:
                                         build --install does not install them
      "bundles": [],                     files shipped beside the DLL, in the zip and at build --install, such as
                                         asset bundles and pictures the code reads
      "items": null,                     an item package folder shipped beside the DLL
      "website": "",                     optional, for manifest.json
      "github": "owner/repo",            optional: the GitHub repository the mod's releases are in. Packaging writes it
                                         into manifest.json, and RETUBED's Mods page then offers each newer release
                                         there to players (tag v<version>, the one zip `package` made attached)
      "retubedVersion": "0.2.20",        optional: the oldest RETUBED the mod works with. Packaging writes it into
                                         manifest.json as "retubed" ("retubed" here is the RETUBED folder). The Mods
                                         page installs no update from GitHub that needs a newer RETUBED, and says so at
                                         a hand install
      "suites": [],                      optional: the self-test suites (default: found in the sources)
      "pairSuites": [],                  optional, TubeKit's own test mods: suites that run only as steps of
                                         tests\\saves\\run_pair.py (they need its config and the save folder of
                                         the step before), which test-kit leaves out
      "companions": [],                  optional, TubeKit's own test mods: folders of other test mods (relative to
                                         this one) that test-kit builds and stages beside it for every suite
      "suiteArgs": {}                    optional, TubeKit's own test mods: {suite: [game arguments]} that test-kit
                                         adds to the game's command line for that suite
      "suiteConfig": {}                  optional, TubeKit's own test mods: {suite: [config files or folders,
                                         relative to this one]} that test-kit copies into the stage's
                                         BepInEx\\config for that suite, as tubekit.py test --config does
      "suiteSound": []                   optional, TubeKit's own test mods: suites test-kit always starts with the
                                         game's sound on, as --sound does, because they need the sound banks
    }

A folder without tubekit.json (TubeKit's own module test mods) is built as a loose mod: every .cs file under it, the
DLL named after the folder, and every other file shipped beside the DLL.
"""
import glob
import os
import re

from .common import GUID_RX, NAME_PART, VERSION_RX, ToolError, plain_name, read_json

FILE = "tubekit.json"
SUITE_CALL = re.compile(r"\.\s*Suite\s*\(\s*\"([A-Za-z0-9_\-]+)\"")
SKIP_DIRS = {"obj", "bin", "build", "dist", "selftest_out", ".git", ".vs", "__pycache__", "node_modules"}
# "github": owner/repo as GitHub spells them, the same rule as RETUBED's Mods page (recomp/release/modupdate.py REPO_RX)
GITHUB_RX = re.compile(r"^(?P<owner>[A-Za-z0-9](?:[A-Za-z0-9]|-(?=[A-Za-z0-9])){0,38})/(?P<repo>[A-Za-z0-9._-]{1,100})$")


def valid_github(s):
    m = GITHUB_RX.match(s) if isinstance(s, str) else None
    return bool(m) and m.group("repo") not in (".", "..") and not m.group("repo").lower().endswith(".git")


class Project:
    def __init__(self, root, data, loose=False):
        self.root = os.path.abspath(root)
        self.data = data
        self.loose = loose

    @classmethod
    def load(cls, start=None):
        """the project of a folder or above it"""
        d = os.path.abspath(start or os.getcwd())
        while True:
            p = os.path.join(d, FILE)
            if os.path.isfile(p):
                try:
                    data = read_json(p)
                except ValueError as e:
                    raise ToolError(f"{p} is not valid JSON: {e}")
                if not isinstance(data, dict):
                    raise ToolError(f"{p} must hold one JSON object.")
                return cls(d, data)
            up = os.path.dirname(d)
            if up == d:
                raise ToolError(f"No {FILE} in {os.path.abspath(start or os.getcwd())} or above it. "
                                "Run this in your mod's folder, or copy TubeKit's template to start a mod.", 2)
            d = up

    @classmethod
    def at(cls, folder):
        """a project folder, or a loose mod folder when it has no tubekit.json"""
        folder = os.path.abspath(folder)
        if os.path.isfile(os.path.join(folder, FILE)):
            return cls.load(folder)
        return cls(folder, {"assembly": plain_name(os.path.basename(folder.rstrip("\\/"))), "sources": "."}, loose=True)

    def get(self, key, default=None):
        v = self.data.get(key)
        return default if v is None else v

    @property
    def guid(self):
        return self.get("guid")

    @property
    def name(self):
        return self.get("name", self.assembly)

    @property
    def version(self):
        return self.get("version")

    @property
    def author(self):
        return self.get("author", "")

    @property
    def namespace(self):
        """the first part of the Mods page's Author-Name-Version: the zip's name and its plugins folder. A team's name,
        such as "H3VR2", or by default the author. The DLL's author (AssemblyCompany) stays the author"""
        return self.data.get("namespace") or self.author

    @property
    def description(self):
        return self.get("description", "")

    @property
    def retubed(self):
        return self.get("retubed")

    @property
    def tubekit(self):
        return self.get("tubekit")

    @property
    def assembly(self):
        return self.data.get("assembly") or plain_name(self.data.get("name") or os.path.basename(self.root))

    @property
    def package_name(self):
        pkg = self.get("package", {}) or {}
        return pkg.get("name") or re.sub(r"[^A-Za-z0-9_]", "_", self.name or self.assembly)

    @property
    def package_files(self):
        pkg = self.get("package", {}) or {}
        return list(pkg.get("files") or [])

    @property
    def bundles(self):
        return list(self.get("bundles", []) or [])

    @property
    def items(self):
        return self.get("items")

    @property
    def website(self):
        return self.get("website", "")

    @property
    def retubed_version(self):
        """the oldest RETUBED the mod works with (x.y.z), or None"""
        v = self.data.get("retubedVersion")
        return v.strip() if isinstance(v, str) and v.strip() else None

    @property
    def github(self):
        """owner/repo of the mod's GitHub releases, or None (no updates from GitHub)"""
        v = self.data.get("github")
        return v.strip() if isinstance(v, str) and v.strip() else None

    def path(self, rel):
        return os.path.normpath(os.path.join(self.root, rel))

    @property
    def src(self):
        return self.path(self.get("sources", "src"))

    def build_dir(self, release=False):
        return self.path(os.path.join("build", "release") if release else "build")

    def dll(self, release=False):
        return os.path.join(self.build_dir(release), self.assembly + ".dll")

    # ---- checks
    def problems(self):
        """sentences for every field that breaks a rule (empty for a loose mod)"""
        if self.loose:
            return []
        out = []
        if not self.guid or not GUID_RX.match(str(self.guid)):
            out.append('tubekit.json: "guid" must be letters, digits, dots, hyphens, and underscores, such as "yourname.mymod".')
        if not self.data.get("name"):
            out.append('tubekit.json: "name" is missing.')
        if not self.version or not VERSION_RX.match(str(self.version)):
            out.append('tubekit.json: "version" must be three numbers, such as "1.0.0".')
        if not str(self.author or "").strip():
            out.append('tubekit.json: "author" is missing. The Mods page shows it.')
        if not self.namespace or not NAME_PART.match(str(self.namespace)):
            out.append('tubekit.json: "namespace" (by default the author) must be letters, digits, and underscores, '
                       'such as "yourname". It is the first part of the zip\'s name.')
        if not self.tubekit or not VERSION_RX.match(str(self.tubekit)):
            out.append('tubekit.json: "tubekit" must be the oldest TubeKit version the mod needs, such as "0.1.0".')
        if not re.match(r"^[A-Za-z_][A-Za-z0-9_.]*$", self.assembly):
            out.append('tubekit.json: "assembly" must be letters, digits, dots, and underscores.')
        if not NAME_PART.match(self.package_name):
            out.append('tubekit.json: "package" "name" must be letters, digits, and underscores, such as "My_Mod".')
        gh = self.data.get("github")
        if gh is not None and not (isinstance(gh, str) and (not gh.strip() or valid_github(gh.strip()))):
            out.append('tubekit.json: "github" must be the repository as owner/repo, such as "yourname/MyMod", '
                       'without https://github.com/ or .git. Leave it out for no updates from GitHub.')
        rv = self.data.get("retubedVersion")
        if rv is not None and not (isinstance(rv, str) and (not rv.strip() or VERSION_RX.match(rv.strip()))):
            out.append('tubekit.json: "retubedVersion" must be the oldest RETUBED the mod works with, three numbers '
                       'such as "0.2.20". Leave it out when any RETUBED with mods will do.')
        return out

    def check(self):
        p = self.problems()
        if p:
            raise ToolError("\n".join(p))

    # ---- files
    def sources(self, release=False):
        """every .cs file of the mod. The release build leaves out SelfTest*.cs"""
        out = []
        base = self.src
        if not os.path.isdir(base):
            raise ToolError(f"No source folder {base}.")
        for dp, dns, fns in os.walk(base):
            dns[:] = sorted(d for d in dns if d.lower() not in SKIP_DIRS)
            for f in sorted(fns):
                if f.lower().endswith(".cs"):
                    if release and f.lower().startswith("selftest"):
                        continue
                    out.append(os.path.join(dp, f))
        return out

    def loose_files(self):
        """a loose mod's files that ship beside its DLL: everything but sources and build folders"""
        out = []
        for dp, dns, fns in os.walk(self.root):
            dns[:] = sorted(d for d in dns if d.lower() not in SKIP_DIRS)
            for f in sorted(fns):
                if not f.lower().endswith((".cs", ".csproj", ".rsp", ".md")):
                    out.append(os.path.join(dp, f))
        return out

    def pair_suites(self):
        """the suites that run only as steps of tests\\saves\\run_pair.py: the "pairSuites" of tubekit.json"""
        listed = self.data.get("pairSuites")
        return [str(x) for x in listed] if isinstance(listed, list) else []

    def companions(self):
        """the folders of the test mods test-kit stages beside this one: the "companions" of tubekit.json"""
        listed = self.data.get("companions")
        return [self.path(str(x)) for x in listed] if isinstance(listed, list) else []

    def suite_args(self, suite):
        """the game arguments test-kit adds for a suite: the "suiteArgs" of tubekit.json"""
        args = self.data.get("suiteArgs")
        got = args.get(suite) if isinstance(args, dict) else None
        return [str(x) for x in got] if isinstance(got, list) else []

    def suite_config(self, suite):
        """the config files or folders test-kit stages for a suite: the "suiteConfig" of tubekit.json, as full paths"""
        conf = self.data.get("suiteConfig")
        got = conf.get(suite) if isinstance(conf, dict) else None
        return [self.path(str(x)) for x in got] if isinstance(got, list) else []

    def suite_sound(self, suite):
        """true when test-kit starts the suite with sound: it is in the "suiteSound" of tubekit.json"""
        listed = self.data.get("suiteSound")
        return isinstance(listed, list) and suite in [str(x) for x in listed]

    def suites(self):
        """the self-test suites: tubekit.json's "suites", else every mod.SelfTest.Suite("name", ...) in the sources"""
        listed = self.data.get("suites")
        if listed:
            return [str(s) for s in listed]
        found = []
        for p in self.sources():
            try:
                with open(p, encoding="utf-8-sig", errors="replace") as f:
                    text = f.read()
            except OSError:
                continue
            for m in SUITE_CALL.finditer(text):
                if m.group(1) not in found:
                    found.append(m.group(1))
        return found

    def newest_source(self):
        files = self.sources() + [os.path.join(self.root, FILE)]
        files = [f for f in files if os.path.isfile(f)]
        return max(files, key=os.path.getmtime) if files else None


def template_dir():
    """TubeKit's project template: <TubeKit>\\template (beside tools)"""
    here = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    return os.path.join(here, "template")


def glob_files(root, pattern):
    return sorted(glob.glob(os.path.join(root, pattern), recursive=True))
