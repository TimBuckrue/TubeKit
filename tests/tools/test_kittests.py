"""`tubekit.py test-kit`: TubeKit's module test mods are found (tests\\<module>\\mod), built (a loose folder of .cs
files, and a project with tubekit.json), their GUID and suites read, each suite run once, and one table printed. The
game is the stand-in of tests\\testing\\fake_game.py, so nothing starts the real game.

    set TUBEKIT_RETUBED=<RETUBED folder>    (see _env.py)
    python tests\\tools\\test_kittests.py
"""
import json
import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _env  # noqa: E402

from tk import kittests  # noqa: E402

LOOSE = """using BepInEx;
using System.Collections;
using TubeKit;

[BepInPlugin("tubekit.tests.alpha", "TubeKit test: alpha", "0.1.0")]
[BepInDependency(TubeKitInfo.Guid, "1.0.0")]
public class AlphaTest : BaseUnityPlugin
{
    void Awake()
    {
        var mod = TubeMod.Register(this);
        mod.SelfTest.Suite("alpha", Run);
        mod.SelfTest.Suite("alpha-more", Run);
    }

    static IEnumerator Run(SelfTestRun run) { run.Check("it ran", true); yield break; }
}
"""


@unittest.skipUnless(_env.READY, _env.WHY)
class KitTests(unittest.TestCase):
    def test_a_run_that_stops_early_never_says_all_pass(self):
        tmp, cleanup = _env.temp("tk_kit_")
        self.addCleanup(cleanup)
        repo = os.path.join(tmp, "repo")
        alpha = os.path.join(repo, "tests", "alpha", "mod")
        os.makedirs(alpha)
        with open(os.path.join(alpha, "AlphaTest.cs"), "w") as f:
            f.write(LOOSE)
        from tk import runner
        real, wait = runner.run, kittests.LEFT_RUNNING_WAIT

        class Stuck:
            """a RETUBED folder whose game never goes away once a suite has run"""
            def __init__(self, r): self._r, self.stuck = r, False
            def __getattr__(self, name): return getattr(self._r, name)
            def game_running(self): return [(1, "game.exe")] if self.stuck else []

        for closes in (False, True):
            r, lines, started = Stuck(_env.retubed()), [], []

            def fake(opts, say=print, r=r, started=started, closes=closes):
                started.append(opts.request.split(":")[1])
                r.stuck = not closes
                return 0, {"passed": True, "reason": "", "results": "", "checks_passed": 1, "checks_failed": 0,
                           "left_running": [1]}
            runner.run, kittests.LEFT_RUNNING_WAIT = fake, 0
            try:
                code, rows = kittests.run_all(r, os.path.join(tmp, "out" + str(int(closes))), tubekit=_env.tubekit_dll(),
                                              window="normal", say=lines.append, repo=repo)
            finally:
                runner.run, kittests.LEFT_RUNNING_WAIT = real, wait
            text = "\n".join(lines)
            if closes:
                # the game went away in the grace time: the run goes on to the next suite
                self.assertEqual((code, started), (0, ["alpha", "alpha-more"]), text)
                self.assertIn("ALL PASS", text)
            else:
                self.assertEqual((code, started), (1, ["alpha"]), text)
                self.assertIn("NOT FINISHED", text)
                self.assertNotIn("ALL PASS", text)

    def test_table(self):
        tmp, cleanup = _env.temp("tk_kit_")
        self.addCleanup(cleanup)
        repo = os.path.join(tmp, "repo")
        alpha = os.path.join(repo, "tests", "alpha", "mod")
        os.makedirs(os.path.join(alpha, "data"))
        with open(os.path.join(alpha, "AlphaTest.cs"), "w") as f:
            f.write(LOOSE)
        with open(os.path.join(alpha, "data", "thing.json"), "w") as f:
            f.write("{}")
        broken = os.path.join(repo, "tests", "broken", "mod")
        os.makedirs(broken)
        with open(os.path.join(broken, "Broken.cs"), "w") as f:
            f.write("this is not C#")
        os.makedirs(os.path.join(repo, "tests", "nomod"))
        self.assertEqual([m for m, _ in kittests.discover(repo)], ["alpha", "broken"])
        os.environ["FAKE_GAME_MODE"] = "pass"
        lines = []
        code, rows = kittests.run_all(_env.retubed(), os.path.join(tmp, "out"), tubekit=_env.tubekit_dll(),
                                      window="normal", say=lines.append, repo=repo,
                                      fake_game=os.path.join(_env.ROOT, "tests", "testing", "fake_game.py"))
        self.assertEqual(code, 1)
        got = [(r["module"], r["suite"], r["passed"]) for r in rows]
        self.assertEqual(got, [("alpha", "alpha", True), ("alpha", "alpha-more", True), ("broken", "-", False)])
        self.assertIn("does not build", rows[2]["reason"])
        text = "\n".join(lines)
        self.assertIn("module  suite", text)
        self.assertIn("FAILED: 1 of 3 suites", text)
        # the request named the GUID read from the built DLL; the loose mod's other files went with it
        with open(os.path.join(tmp, "out", "alpha.alpha", "fake_args.json")) as f:
            args = json.load(f)
        self.assertEqual(args[args.index("-tubekit-selftest") + 1], "tubekit.tests.alpha:alpha")
        staged = os.path.join(tmp, "out", "alpha.alpha", "_stage", "BepInEx", "plugins", "alpha")
        self.assertTrue(os.path.isfile(os.path.join(staged, "TubeKitTestAlpha.dll")))
        self.assertTrue(os.path.isfile(os.path.join(staged, "data", "thing.json")))
        # TubeKit's own build is staged with the repository's python folder and its data files beside it
        tk = os.path.join(tmp, "out", "alpha.alpha", "_stage", "BepInEx", "plugins", "H3VR2-TubeKit")
        for rel in ("TubeKit.dll", "python/tk_run.py", "python/tubekit_py/__init__.py",
                    "python/tubekit_py/data/h3vr_spawner_folders.json"):
            self.assertTrue(os.path.isfile(os.path.join(tk, *rel.split("/"))), rel)

    def test_companions_and_suite_args(self):
        tmp, cleanup = _env.temp("tk_kit_companion_")
        self.addCleanup(cleanup)
        repo = os.path.join(tmp, "repo")
        mod = os.path.join(repo, "tests", "gamma", "mod")
        other = os.path.join(repo, "tests", "gamma", "other")
        os.makedirs(os.path.join(mod, "src"))
        os.makedirs(other)
        with open(os.path.join(mod, "src", "Gamma.cs"), "w") as f:
            f.write(LOOSE.replace("tubekit.tests.alpha", "tubekit.tests.gamma").replace("AlphaTest", "GammaTest"))
        with open(os.path.join(mod, "tubekit.json"), "w") as f:
            json.dump({"guid": "tubekit.tests.gamma", "name": "Gamma", "version": "0.1.0", "author": "TubeKit_Tests",
                       "tubekit": "1.0.0", "assembly": "TubeKitTestGamma", "suites": ["alpha", "alpha-more"],
                       "companions": ["..\\other"], "suiteArgs": {"alpha-more": ["-gamma-variant", "late"]},
                       "suiteConfig": {"alpha": ["config"]}, "suiteSound": ["alpha-more"]}, f)
        os.makedirs(os.path.join(mod, "config"))
        with open(os.path.join(mod, "config", "retubed.tubekit.cfg"), "w") as f:
            f.write("[Sounds]\nLogSoundNames = true\n")
        with open(os.path.join(other, "Other.cs"), "w") as f:
            f.write('using BepInEx;\n[BepInPlugin("tubekit.tests.other", "Other", "0.1.0")]\n'
                    'public class OtherPlugin : BaseUnityPlugin { }\n')
        os.environ["FAKE_GAME_MODE"] = "pass"
        from tk import runner
        sound = {}
        real = runner.run

        def spy(opts, **kw):
            sound[opts.request.split(":")[1]] = opts.sound
            return real(opts, **kw)
        runner.run = spy
        try:
            code, rows = kittests.run_all(_env.retubed(), os.path.join(tmp, "out"), tubekit=_env.tubekit_dll(),
                                          window="normal", say=lambda s: None, repo=repo,
                                          fake_game=os.path.join(_env.ROOT, "tests", "testing", "fake_game.py"))
        finally:
            runner.run = real
        # "suiteSound" starts that suite with sound without --sound, and "suiteConfig" stages its config for its suite only
        self.assertEqual(sound, {"alpha": False, "alpha-more": True})
        for suite, staged in (("alpha", True), ("alpha-more", False)):
            cfg = os.path.join(tmp, "out", f"gamma.{suite}", "_stage", "BepInEx", "config", "retubed.tubekit.cfg")
            self.assertEqual(os.path.isfile(cfg), staged, suite)
        self.assertEqual(code, 0, rows)
        self.assertEqual([(r["suite"], r["passed"]) for r in rows], [("alpha", True), ("alpha-more", True)])
        for suite, extra in (("alpha", []), ("alpha-more", ["-gamma-variant", "late"])):
            with open(os.path.join(tmp, "out", f"gamma.{suite}", "fake_args.json")) as f:
                args = json.load(f)
            self.assertEqual([a for a in args if a in ("-gamma-variant", "late")], extra, suite)
            plugins = os.path.join(tmp, "out", f"gamma.{suite}", "_stage", "BepInEx", "plugins")
            self.assertTrue(os.path.isfile(os.path.join(plugins, "gamma", "TubeKitTestGamma.dll")))
            companion = [d for d in os.listdir(plugins) if d.startswith("gamma_")]
            self.assertEqual(len(companion), 1, os.listdir(plugins))
            self.assertTrue(os.path.isfile(os.path.join(plugins, companion[0], "TubeKitTestGammaCompanion1.dll")))

    def test_kit_layout_and_zip(self):
        import zipfile
        from tk import kitpack
        tmp, cleanup = _env.temp("tk_kitpack_")
        self.addCleanup(cleanup)
        path = kitpack.package(_env.tubekit_dll(), tmp, say=lambda s: None)
        self.assertEqual(os.path.basename(path), f"H3VR2-TubeKit-{kitpack.version()}.zip")
        with zipfile.ZipFile(path) as z:
            names = set(z.namelist())
        for n in ("manifest.json", "TubeKit.dll", "python/tk_run.py", "python/tubekit_py/data/h3vr_spawner_folders.json",
                  "tools/tubekit.py", "tools/tk/runner.py", "tools/gameapi/gameapi.py", "README.md", "LICENSE",
                  "New Unity Project.cmd", "Update Unity Project.cmd"):
            self.assertIn(n, names)
        self.assertFalse([n for n in names if "__pycache__" in n or "/tests/" in n], names)
        for n in ("template/tubekit.json", "template/src/MyMod.cs", "template/build.cmd", "docs/LLM.md",
                  "docs/QUICKSTART.md", "docs/recipes/settings-page.md"):
            self.assertIn(n, names)
        self.assertFalse([n for n in names if n.startswith("docs/") and n.endswith("DESIGN.md")], names)
        # `new` works from the installed layout: its template is beside its tools
        import subprocess
        import zipfile as Z
        inst = os.path.join(tmp, "installed")
        with Z.ZipFile(path) as z:
            z.extractall(inst)
        mod = os.path.join(tmp, "My Lamp")
        p = subprocess.run([sys.executable, os.path.join(inst, "tools", "tubekit.py"), "new", mod, "--author", "tester"],
                           capture_output=True, encoding="utf-8", errors="replace")
        self.assertEqual(p.returncode, 0, p.stdout + p.stderr)
        self.assertTrue(os.path.isfile(os.path.join(mod, "src", "MyLamp.cs")))
        self.check_weenies(names, inst)
        print(f"\n  kit zip {os.path.getsize(path) / 1024:.0f} KB; template and guides "
              f"{sum(z.file_size for z in Z.ZipFile(path).infolist() if z.filename.startswith(('template/', 'docs/'))) / 1024:.0f} KB unpacked")
        self.assertTrue(os.path.isfile(os.path.join(_env.ROOT, "src", "Vendo", "h3vr_spawner_folders.json")),
                        "the source file must stay where it is")

    def check_weenies(self, names, inst):
        """TubeKit 4 Weenies ships: every page, the pictures its pages show and no other, not the writers' files, and
        every relative link of a page leads to a file of the installed copy, as TubeKit > Documentation opens it"""
        import re
        repo = os.path.join(_env.ROOT, "docs", "weenies")
        pages = sorted(f for f in os.listdir(repo) if f.endswith(".md") and not f.startswith("_"))
        self.assertIn("README.md", pages)
        for p in pages:
            self.assertIn("docs/weenies/" + p, names)
        self.assertFalse([n for n in names if n.startswith("docs/weenies/_")], "the writers' files stay out")
        shown = set()
        for p in pages:
            with open(os.path.join(repo, p), encoding="utf-8") as f:
                shown.update(re.findall(r"\]\(img/([^)\s#]+)", f.read()))
        self.assertTrue(shown, "the pages show pictures")
        img = {n[len("docs/weenies/img/"):] for n in names if n.startswith("docs/weenies/img/")}
        self.assertEqual(img, shown, "the pictures the pages show, and no other")
        here = os.path.join(inst, "docs", "weenies")
        for p in pages:
            with open(os.path.join(here, p), encoding="utf-8") as f:
                text = re.sub(r"```.*?```", "", f.read(), flags=re.S)
            for target in re.findall(r"\]\(([^)\s]+)\)", text):
                if re.match(r"^[a-z]+:", target) or target.startswith("#"):
                    continue
                dest = os.path.normpath(os.path.join(here, target.split("#")[0]))
                self.assertTrue(os.path.exists(dest), f"{p}: {target} is not in the installed copy")
        # TubeKit > Documentation finds the index beside the tools, and TubeKit > Unity Manual finds UNITY.md
        menus = os.path.join(_env.ROOT, "unity", "com.retubed.tubekit", "Editor", "UI", "Menus.cs")
        with open(menus, encoding="utf-8") as f:
            src = f.read()
        self.assertIn('GuidePage = "weenies/README.md"', src)
        self.assertIn('ManualPage = "UNITY.md"', src)
        self.assertIn('[MenuItem("TubeKit/Documentation"', src)
        self.assertIn('[MenuItem("TubeKit/Unity Manual"', src)
        self.assertTrue(os.path.isfile(os.path.join(inst, "docs", "weenies", "README.md")))
        self.assertTrue(os.path.isfile(os.path.join(inst, "docs", "UNITY.md")))


class StaleBuildTest(unittest.TestCase):
    def test_repo_build_older_than_sources_is_refused(self):
        import importlib
        import shutil
        import time
        tmp, cleanup = _env.temp("tk_stale_")
        self.addCleanup(cleanup)
        shutil.copytree(os.path.join(_env.ROOT, "tools", "tk"), os.path.join(tmp, "tools", "tk"),
                        ignore=shutil.ignore_patterns("__pycache__"))
        os.makedirs(os.path.join(tmp, "src", "Core"))
        os.makedirs(os.path.join(tmp, "build"))
        dll = os.path.join(tmp, "build", "TubeKit.dll")
        with open(dll, "w") as f:
            f.write("x")
        time.sleep(0.05)
        with open(os.path.join(tmp, "src", "Core", "New.cs"), "w") as f:
            f.write("// newer than the build")
        sys.path.insert(0, os.path.join(tmp, "tools"))
        saved = {k: v for k, v in sys.modules.items() if k == "tk" or k.startswith("tk.")}
        for k in saved:
            del sys.modules[k]
        try:
            copy = importlib.import_module("tk.retubed")
            common = importlib.import_module("tk.common")
            with self.assertRaises(common.ToolError) as e:
                copy.stale_repo_build(dll)
            self.assertIn("older than", str(e.exception))
            os.utime(dll, None)
            copy.stale_repo_build(dll)                   # built again: taken
            copy.stale_repo_build(os.path.join(tmp, "elsewhere", "TubeKit.dll"))   # not the repository's build: no check
        finally:
            sys.path.remove(os.path.join(tmp, "tools"))
            for k in [k for k in sys.modules if k == "tk" or k.startswith("tk.")]:
                del sys.modules[k]
            sys.modules.update(saved)


class KitDocsOffline(unittest.TestCase):
    """TubeKit 4 Weenies in the players' zip and in kit-install's folder, with a stand-in DLL: the layout copies the DLL
    as a file, so nothing needs RETUBED or a build"""

    # the whole zip. The planned 60 pictures of TubeKit 4 Weenies come to about 10 MB, the rest of the zip to under 2 MB.
    # Above this, pictures are too large or not compressed (the style guide's limit is 400 KB a picture)
    MAX_ZIP = 20 * 1024 * 1024

    def setUp(self):
        self.tmp, cleanup = _env.temp("tk_kitdocs_")
        self.addCleanup(cleanup)
        self.dll = os.path.join(self.tmp, "TubeKit.dll")
        with open(self.dll, "wb") as f:
            f.write(b"MZ stand-in")

    def shown_pictures(self):
        import re
        repo = os.path.join(_env.ROOT, "docs", "weenies")
        shown = set()
        for p in os.listdir(repo):
            if p.endswith(".md") and not p.startswith("_"):
                with open(os.path.join(repo, p), encoding="utf-8") as f:
                    shown.update(re.findall(r"\]\(img/([^)\s#]+)", f.read()))
        return shown

    def test_zip_carries_the_pages_and_stays_small(self):
        import zipfile
        from tk import kitpack
        self.assertIn("weenies", kitpack.DOCS)
        path = kitpack.package(self.dll, os.path.join(self.tmp, "dist"), say=lambda s: None)
        size = os.path.getsize(path)
        self.assertLess(size, self.MAX_ZIP, f"the zip is {size / 1e6:.1f} MB")
        with zipfile.ZipFile(path) as z:
            names = set(z.namelist())
            readme = z.read("README.md").decode("utf-8")
        self.assertIn("docs/weenies/README.md", names)
        self.assertEqual({n[len("docs/weenies/img/"):] for n in names if n.startswith("docs/weenies/img/")},
                         self.shown_pictures())
        # the README beside TubeKit.dll points a beginner at the index, by a link that works in the unpacked folder
        self.assertIn("](docs/weenies/README.md)", readme)
        self.assertLess(readme.index("docs/weenies/README.md"), readme.index("## Documentation"),
                        "the README names TubeKit 4 Weenies before its table of documents")

    def test_kit_install_puts_the_pages_in_tubekits_folder(self):
        from tk import kitpack
        from tk.retubed import Retubed
        root = os.path.join(self.tmp, "RETUBED")
        core = os.path.join(root, "recompdata", "mods", "BepInEx", "core")
        os.makedirs(core)
        with open(os.path.join(core, "BepInEx.dll"), "w") as f:
            f.write("x")
        r = Retubed(root)
        r.game_running = lambda: []                     # a stand-in RETUBED: no game to look for
        dest = kitpack.install(self.dll, r, say=lambda s: None)
        here = os.path.join(dest, "docs", "weenies")
        self.assertTrue(os.path.isfile(os.path.join(here, "README.md")))
        self.assertFalse(os.path.exists(os.path.join(here, "_style.md")), "the writers' files stay out")
        self.assertEqual(set(os.listdir(os.path.join(here, "img"))), self.shown_pictures())

    def test_tools_readme_names_every_guide(self):
        from tk import kitpack
        with open(os.path.join(_env.ROOT, "tools", "README.md"), encoding="utf-8") as f:
            line = next(x for x in f if x.startswith("| `python tubekit.py kit-install`"))
        for d in kitpack.DOCS:
            self.assertIn(f"`{d}`", line, f"tools\\README.md does not say that kit-install carries {d}")


if __name__ == "__main__":
    unittest.main()
