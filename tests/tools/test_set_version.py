"""tools\\set_version.py: every place that names TubeKit's version agrees in the repository, and a change of version
reaches every place, on a copy of the repository. Offline: nothing is built and nothing runs the game.

    python tests\\tools\\test_set_version.py
"""
import contextlib
import io
import os
import re
import shutil
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools"))
import set_version  # noqa: E402

IGNORE = shutil.ignore_patterns(".git", "build", "dist", "_out", "_check", "Library", "Temp", "Logs", "obj",
                                "__pycache__", "img", "selftest_out", "*.png", "*.jpg", "*.dll", "*.f45t", "*.f45m")


def run(*args):
    out = io.StringIO()
    with contextlib.redirect_stdout(out), contextlib.redirect_stderr(out):
        code = set_version.main(list(args))
    return code, out.getvalue()


def read(root, *parts):
    with open(os.path.join(root, *parts), encoding="utf-8") as f:
        return f.read()


class TheRepository(unittest.TestCase):
    def test_every_place_agrees(self):
        code, out = run("--check")
        self.assertEqual(code, 0, out)
        self.assertIn("every place agrees", out)

    def test_every_place_is_found(self):
        for rel, pat, least in set_version.PLACES:
            if rel in set_version.absent_notes(ROOT):
                continue
            self.assertGreaterEqual(len(re.findall(pat, read(ROOT, rel), re.M)), least, f"{rel}: {pat}")
        self.assertTrue(set_version.newest_heading(read(ROOT, "docs", "CHANGES.md")))
        names = {name for _, _, name, _ in set_version.feature_minimums(ROOT)}
        for name in ("ActionsVersion", "LevelsVersion", "FormatSixVersion", "HubPartsVersion", "SoundsVersion"):
            self.assertIn(name, names)

    def test_arguments(self):
        self.assertEqual(run()[0], 2)
        self.assertEqual(run("1.0", "--root", ROOT)[0], 2)
        self.assertEqual(run("1.0.0", "--check")[0], 2)


class OnACopy(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.mkdtemp(prefix="tk_setversion_")
        self.addCleanup(shutil.rmtree, self.tmp, True)
        self.root = os.path.join(self.tmp, "repo")
        shutil.copytree(ROOT, self.root, ignore=IGNORE)
        self.old = set_version.current(self.root)
        self.minimums = {name: v for _, _, name, v in set_version.feature_minimums(self.root)}

    def changes_heading(self, note):
        p = os.path.join(self.root, "docs", "CHANGES.md")
        text = read(self.root, "docs", "CHANGES.md")
        h = set_version.newest_heading(text)
        with open(p, "w", encoding="utf-8", newline="") as f:
            f.write(text[:h[2].start()] + "## " + h[0] + " (" + note + ")" + text[h[2].end():])

    def test_an_unreleased_version_moves_everywhere(self):
        self.changes_heading("not released yet")
        code, out = run("9.8.7", "--root", self.root)
        self.assertEqual(code, 0, out)
        self.assertIn("never released", out)
        self.assertIn('Version = "9.8.7"', read(self.root, "src", "Core", "TubeKitInfo.cs"))
        self.assertIn('AssemblyVersion("9.8.7.0")', read(self.root, "src", "Core", "AssemblyInfo.cs"))
        self.assertIn('"version": "9.8.7"', read(self.root, "unity", "com.retubed.tubekit", "package.json"))
        self.assertTrue(read(self.root, "docs", "CHANGES.md").find("## 9.8.7 (not released yet)") >= 0)
        self.assertEqual(run("--check", "--root", self.root)[0], 0)
        # nothing names the version that never shipped
        word = set_version.mention(self.old)
        left = [rel for rel in set_version.text_files(self.root) if rel != os.path.join("docs", "CHANGES.md")
                and word.search(read(self.root, rel))]
        self.assertEqual(left, [])
        # what it must not touch: a mod's minimum and the version a shipped feature needs
        self.assertIn('"tubekit": "1.0.0"', read(self.root, "template", "tubekit.json"))
        self.assertIn('VendoButtonsVersion = "' + self.minimums["VendoButtonsVersion"] + '"',
                      read(self.root, "unity", "com.retubed.tubekit", "Editor", "Export", "ItemExporter.cs"))
        self.assertIn('BuiltForGameBuild = "v200609"', read(self.root, "src", "Core", "TubeKitInfo.cs"))
        # the features of the version under way move with it, those of a shipped version stay
        after = {name: v for _, _, name, v in set_version.feature_minimums(self.root)}
        self.assertEqual(set(after), set(self.minimums))
        for name, v in self.minimums.items():
            self.assertEqual(after[name], "9.8.7" if v == self.old else v, name)

    def test_check_refuses_a_feature_newer_than_the_version(self):
        p = os.path.join(self.root, "unity", "com.retubed.tubekit", "Editor", "Levels", "LevelExporter.cs")
        text = read(self.root, "unity", "com.retubed.tubekit", "Editor", "Levels", "LevelExporter.cs")
        with open(p, "w", encoding="utf-8", newline="") as f:
            f.write(text.replace('LevelsVersion = "' + self.minimums["LevelsVersion"] + '"', 'LevelsVersion = "99.0.0"'))
        code, out = run("--check", "--root", self.root)
        self.assertEqual(code, 1, out)
        self.assertIn('LevelsVersion = "99.0.0" is newer than TubeKit ' + self.old, out)

    def test_a_released_version_keeps_its_mentions(self):
        self.changes_heading("2027-01-01")
        code, out = run("9.8.7", "--root", self.root)
        self.assertEqual(code, 0, out)
        self.assertNotIn("never released", out)
        changes = read(self.root, "docs", "CHANGES.md")
        self.assertLess(changes.index("## 9.8.7 (not released yet)"), changes.index("## " + self.old + " (2027-01-01)"))
        # the oldest TubeKit that replaces sounds stays the release that added it
        sounds = read(self.root, "unity", "com.retubed.tubekit", "Editor", "Profile", "SoundExport.cs")
        self.assertIn('SoundsVersion = "' + self.minimums["SoundsVersion"] + '"', sounds)
        self.assertIn("TubeKit 9.8.7 for game build", read(self.root, "docs", "weenies", "start-install-tubekit.md"))
        self.assertEqual(run("--check", "--root", self.root)[0], 0)

    def test_check_names_a_place_that_disagrees(self):
        p = os.path.join(self.root, "unity", "com.retubed.tubekit", "package.json")
        text = read(self.root, "unity", "com.retubed.tubekit", "package.json")
        with open(p, "w", encoding="utf-8", newline="") as f:
            f.write(text.replace('"version": "' + self.old + '"', '"version": "9.9.1"'))
        q = os.path.join(self.root, "docs", "weenies", "start-install-tubekit.md")
        text = read(self.root, "docs", "weenies", "start-install-tubekit.md")
        with open(q, "w", encoding="utf-8", newline="") as f:
            f.write(text.replace("TubeKit " + self.old + " for game build", "TubeKit 9.9.2 for game build"))
        code, out = run("--check", "--root", self.root)
        self.assertEqual(code, 1, out)
        self.assertIn("package.json", out)
        self.assertIn("start-install-tubekit.md", out)
        self.assertIn("2 place(s) disagree", out)

    def test_dry_run_writes_nothing(self):
        before = read(self.root, "src", "Core", "TubeKitInfo.cs")
        code, out = run("9.8.7", "--dry-run", "--root", self.root)
        self.assertEqual(code, 0, out)
        self.assertIn("would change", out)
        self.assertEqual(before, read(self.root, "src", "Core", "TubeKitInfo.cs"))


class WithoutTheDesignNotes(OnACopy):
    """the published tree: the design notes and the research notes left out. Every test of OnACopy runs on it too"""

    def setUp(self):
        super().setUp()
        for rel in sorted(set_version.DESIGN_NOTES):
            p = os.path.join(self.root, rel)
            if os.path.isfile(p):
                os.remove(p)
        shutil.rmtree(os.path.join(self.root, "docs", "research"), True)

    def test_check_skips_the_absent_notes(self):
        code, out = run("--check", "--root", self.root)
        self.assertEqual(code, 0, out)
        self.assertIn("docs" + os.sep + "DESIGN.md: not in this tree (a design note the published tree leaves out), so it is skipped.", out)
        self.assertNotIn("the file is missing", out)

    def test_a_missing_file_that_is_not_a_note_still_fails(self):
        os.remove(os.path.join(self.root, "tools", "tk", "results.py"))
        code, out = run("--check", "--root", self.root)
        self.assertEqual(code, 1, out)
        self.assertIn("results.py: the file is missing", out)


if __name__ == "__main__":
    unittest.main()
