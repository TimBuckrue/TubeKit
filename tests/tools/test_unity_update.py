"""`tubekit.py unity-update` and Update Unity Project.cmd, offline: a Unity project whose TubeKit for Unity was copied in
by hand, or whose manifest names an old install, is found, said, asked about once, and moved onto the package beside
the tools. Made-up project folders in a temporary folder, and a stand-in for the Recycle Bin, so nothing reaches the
real one. The .cmd itself is run through cmd with a project path holding spaces, an ampersand, and parentheses.

    python tests\\tools\\test_unity_update.py
"""
import json
import os
import shutil
import subprocess
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _env  # noqa: E402

from tk import unitynew  # noqa: E402
from tk.common import ToolError  # noqa: E402

PACKAGE = os.path.join(_env.ROOT, "unity", "com.retubed.tubekit")
CMD = os.path.join(_env.ROOT, "Update Unity Project.cmd")
OURS = unitynew.package_version(PACKAGE)
# a script the package has, by its .meta, for the copy whose scripts have other IDs
A_SCRIPT = os.path.join("Editor", "Profile", "ModBuild.cs.meta")


class Recycler:
    """the Recycle Bin's stand-in: moves each path into a folder of its own, so a test can see what went"""

    def __init__(self, folder, fail=False):
        self.folder, self.fail, self.calls = folder, fail, []

    def __call__(self, paths):
        self.calls.append(list(paths))
        if self.fail and paths:
            raise ToolError(f"{paths[0]} could not go to the Recycle Bin. Close the programs that use it and try again.", 1)
        os.makedirs(self.folder, exist_ok=True)
        for i, p in enumerate(paths):
            shutil.move(p, os.path.join(self.folder, f"{len(self.calls)}_{i}_{os.path.basename(p)}"))


class UnityUpdateTest(unittest.TestCase):
    def setUp(self):
        self.tmp, cleanup = _env.temp("tk_unity_update_")
        self.addCleanup(cleanup)
        self.bin = Recycler(os.path.join(self.tmp, "_bin"))

    # ---- made-up projects
    def project(self, name="My Project", entry="same", unity=unitynew.UNITY):
        dest = os.path.join(self.tmp, name)
        os.makedirs(os.path.join(dest, "Assets"))
        os.makedirs(os.path.join(dest, "ProjectSettings"))
        os.makedirs(os.path.join(dest, "Packages"))
        deps = {"com.unity.render-pipelines.universal": "17.3.0"}
        if entry == "same":
            deps[unitynew.PACKAGE] = unitynew.file_reference(PACKAGE, os.path.join(dest, "Packages"))
        elif entry is not None:
            deps[unitynew.PACKAGE] = entry
        with open(os.path.join(dest, "Packages", "manifest.json"), "w", encoding="utf-8", newline="\n") as f:
            f.write(json.dumps({"dependencies": deps}, indent=2) + "\n")
        if unity:
            with open(os.path.join(dest, unitynew.VERSION_FILE), "w", encoding="utf-8", newline="\n") as f:
                f.write(f"m_EditorVersion: {unity}\nm_EditorVersionWithRevision: {unity} (0)\n")
        return dest

    def copy(self, folder, version="1.1.1", same_ids=True):
        """a copy of the package as a maker leaves it: package.json, a .meta beside it, and one script's .meta"""
        os.makedirs(os.path.join(folder, "Editor", "Profile"))
        with open(os.path.join(folder, "package.json"), "w", encoding="utf-8") as f:
            json.dump({"name": unitynew.PACKAGE, "version": version}, f)
        with open(folder + ".meta", "w", encoding="utf-8") as f:
            f.write("fileFormatVersion: 2\nguid: 0123456789abcdef0123456789abcdef\n")
        with open(os.path.join(PACKAGE, A_SCRIPT), encoding="utf-8") as f:
            meta = f.read()
        if not same_ids:
            meta = "fileFormatVersion: 2\nguid: ffffffffffffffffffffffffffffffff\n"
        with open(os.path.join(folder, A_SCRIPT), "w", encoding="utf-8") as f:
            f.write(meta)
        return folder

    def run_update(self, dest, answer="y", recycler=None, yes=False):
        out, asked = [], []

        def ask(q):
            asked.append(q)
            return answer
        code = unitynew.update(dest, package=PACKAGE, yes=yes, ask=ask, say=out.append, recycler=recycler or self.bin)
        return code, out, asked

    def manifest(self, dest):
        with open(os.path.join(dest, "Packages", "manifest.json"), encoding="utf-8") as f:
            return f.read()

    def entry(self, dest):
        return json.loads(self.manifest(dest))["dependencies"].get(unitynew.PACKAGE)

    def want(self, dest):
        return unitynew.file_reference(PACKAGE, os.path.join(dest, "Packages"))

    def head(self, dest):
        return [f"Unity project: {dest}", f"TubeKit for Unity in RETUBED: {OURS}"]

    # ---- the cases
    def test_already_on_the_package(self):
        dest = self.project()
        before = self.manifest(dest)
        code, out, asked = self.run_update(dest)
        self.assertEqual(code, 0)
        self.assertEqual(out, self.head(dest) + ["This project already uses TubeKit for Unity from RETUBED. Nothing was changed."])
        self.assertEqual(asked, [])
        self.assertEqual(self.manifest(dest), before)
        self.assertEqual(self.bin.calls, [])

    def test_one_copy_under_assets(self):
        dest = self.project(entry=None)
        c = self.copy(os.path.join(dest, "Assets", "TubeKit", "com.retubed.tubekit"))
        code, out, asked = self.run_update(dest)
        self.assertEqual(code, 0)
        self.assertEqual(out, self.head(dest) + [
            f"A copy of TubeKit for Unity 1.1.1 is in {c}.",
            "",
            f"After the update the project uses TubeKit for Unity {OURS} from RETUBED and follows its updates. The copy goes to the Recycle Bin, never deleted for good.",
            "",
            "Packages\\manifest.json now names TubeKit for Unity in RETUBED.",
            f"{c} is in the Recycle Bin.",
            "Open the project in Unity. It imports TubeKit for Unity again, which takes a minute or two."])
        self.assertEqual(asked, ["Update the project? Type Y and press Enter: "])
        self.assertEqual(self.entry(dest), self.want(dest))
        self.assertEqual(self.bin.calls, [[c, c + ".meta"]])
        self.assertFalse(os.path.exists(c))
        self.assertTrue(os.path.isdir(os.path.join(dest, "Assets", "TubeKit")), "only the copy goes, not the folder it sat in")

    def test_embedded_copy_under_packages(self):
        dest = self.project(entry=None)
        c = self.copy(os.path.join(dest, "Packages", "com.retubed.tubekit"), version=OURS)
        os.remove(c + ".meta")
        code, out, _ = self.run_update(dest)
        self.assertEqual(code, 0)
        self.assertIn(f"A copy of TubeKit for Unity {OURS} is in {c}.", out)
        self.assertEqual(self.entry(dest), self.want(dest))
        self.assertEqual(self.bin.calls, [[c]])

    def test_several_copies_after_one_question(self):
        dest = self.project(entry="file:D:/Old/RETUBED/recompdata/mods/BepInEx/plugins/H3VR2-TubeKit/unity/com.retubed.tubekit")
        a = self.copy(os.path.join(dest, "Assets", "A", "com.retubed.tubekit"))
        b = self.copy(os.path.join(dest, "Assets", "B", "Deep", "TubeKit for Unity"), version="1.0.0")
        e = self.copy(os.path.join(dest, "Packages", "TubeKit"), version="1.1.0")
        # folders Unity skips, and a package that is not TubeKit's
        self.copy(os.path.join(dest, "Assets", "Old~", "com.retubed.tubekit"))
        self.copy(os.path.join(dest, "Assets", ".hidden", "com.retubed.tubekit"))
        other = os.path.join(dest, "Assets", "Other")
        os.makedirs(other)
        with open(os.path.join(other, "package.json"), "w", encoding="utf-8") as f:
            json.dump({"name": "com.someone.else"}, f)
        code, out, asked = self.run_update(dest)
        self.assertEqual(code, 0)
        self.assertEqual(len(asked), 1)
        for c, v in ((a, "1.1.1"), (b, "1.0.0"), (e, "1.1.0")):
            self.assertIn(f"A copy of TubeKit for Unity {v} is in {c}.", out)
        self.assertIn("Packages\\manifest.json names TubeKit for Unity at "
                      + os.path.normpath("D:/Old/RETUBED/recompdata/mods/BepInEx/plugins/H3VR2-TubeKit/unity/com.retubed.tubekit")
                      + ", which is not there.", out)
        self.assertIn(f"After the update the project uses TubeKit for Unity {OURS} from RETUBED and follows its updates. The copies go to the Recycle Bin, never deleted for good.", out)
        self.assertEqual(sorted(self.bin.calls[0]), sorted([a, a + ".meta", b, b + ".meta", e, e + ".meta"]))
        self.assertTrue(os.path.isdir(other) and os.path.isdir(os.path.join(dest, "Assets", "Old~", "com.retubed.tubekit")))
        self.assertEqual(self.entry(dest), self.want(dest))

    def test_old_line_and_no_copy(self):
        cases = (("file:../../Gone/com.retubed.tubekit", "at {target}, which is not there"),
                 ("https://github.com/someone/tubekit.git", "as https://github.com/someone/tubekit.git"),
                 ("file:../old/com.retubed.tubekit-1.0.0.tgz", "as file:../old/com.retubed.tubekit-1.0.0.tgz"),
                 ("1.1.1", "as 1.1.1"))
        for n, (value, said) in enumerate(cases):
            with self.subTest(value=value):
                dest = self.project(name=f"P{n}", entry=value)
                target = os.path.normpath(os.path.join(dest, "Packages", "../../Gone/com.retubed.tubekit"))
                code, out, _ = self.run_update(dest)
                self.assertEqual(code, 0)
                self.assertIn("Packages\\manifest.json names TubeKit for Unity " + said.format(target=target) + ".", out)
                self.assertIn(f"After the update the project uses TubeKit for Unity {OURS} from RETUBED and follows its updates.", out)
                self.assertEqual(self.entry(dest), self.want(dest))
        self.assertEqual(self.bin.calls, [[], [], [], []])

    def test_an_old_existing_folder(self):
        old = self.copy(os.path.join(self.tmp, "Old RETUBED", "com.retubed.tubekit"), version="1.0.0")
        dest = self.project(entry=unitynew.file_reference(old, os.path.join(self.tmp, "My Project", "Packages")))
        code, out, _ = self.run_update(dest)
        self.assertIn(f"Packages\\manifest.json names TubeKit for Unity at {old}.", out)
        self.assertEqual(self.entry(dest), self.want(dest))
        self.assertTrue(os.path.isdir(old), "a folder outside the project is never moved")
        self.assertEqual(self.bin.calls, [[]])

    def test_no_line_and_no_copy(self):
        dest = self.project(entry=None)
        code, out, _ = self.run_update(dest)
        self.assertIn("The project does not name TubeKit for Unity in Packages\\manifest.json.", out)
        self.assertEqual(self.entry(dest), self.want(dest))

    def test_not_a_unity_project(self):
        empty = os.path.join(self.tmp, "Just a folder")
        os.makedirs(empty)
        half = self.project(name="No Manifest")
        os.remove(os.path.join(half, "Packages", "manifest.json"))
        for dest in (empty, half, os.path.join(self.tmp, "Missing")):
            with self.assertRaises(ToolError) as cm:
                self.run_update(dest)
            self.assertEqual(str(cm.exception), f"{dest} is not a Unity project. A Unity project's folder holds Assets, "
                             "Packages\\manifest.json, and ProjectSettings. Give the folder you open in Unity Hub.")
            self.assertEqual(cm.exception.code, 2)

    def test_quotes_and_spaces_around_a_typed_path(self):
        dest = self.project()
        code, out, _ = self.run_update(f'  "{dest}"  ')
        self.assertEqual(out[0], f"Unity project: {dest}")

    @unittest.skipUnless(sys.platform == "win32", "Unity's lock is a Windows file share rule")
    def test_unity_has_it_open(self):
        dest = self.project(entry=None)
        c = self.copy(os.path.join(dest, "Assets", "com.retubed.tubekit"))
        lock = os.path.join(dest, unitynew.LOCK_FILE)
        os.makedirs(os.path.dirname(lock))
        with open(lock, "w") as f:
            f.write("")
        # a lock file a Unity that ended left behind: closed
        self.assertFalse(unitynew.unity_open(dest))
        # held as Unity holds it: open with no sharing, which a write by anyone else is refused
        import ctypes
        from ctypes import wintypes
        k32 = ctypes.WinDLL("kernel32", use_last_error=True)
        k32.CreateFileW.restype = wintypes.HANDLE
        h = k32.CreateFileW(lock, 0x80000000 | 0x40000000, 0, None, 3, 0x80, None)
        self.assertNotEqual(h, wintypes.HANDLE(-1).value)
        try:
            self.assertTrue(unitynew.unity_open(dest))
            before = self.manifest(dest)
            with self.assertRaises(ToolError) as cm:
                self.run_update(dest)
            self.assertEqual(str(cm.exception), "Unity has this project open. Close Unity, then run this again.")
            self.assertEqual(self.manifest(dest), before)
            self.assertTrue(os.path.isdir(c))
        finally:
            k32.CloseHandle(h)

    def test_another_unity_version(self):
        dest = self.project(unity="6000.3.31f1")
        code, out, _ = self.run_update(dest)
        self.assertEqual(out[2], f"This project is for Unity 6000.3.31f1. TubeKit is made for Unity {unitynew.UNITY}.")
        self.assertEqual(out[3], "This project already uses TubeKit for Unity from RETUBED. Nothing was changed.")

    def test_a_newer_copy_is_asked_about(self):
        dest = self.project(entry=None)
        c = self.copy(os.path.join(dest, "Assets", "com.retubed.tubekit"), version="9.0.0")
        code, out, asked = self.run_update(dest, answer="n")
        self.assertEqual(code, 0)
        self.assertIn(f"The copy in {c} is newer than RETUBED's. Updating moves the project back to {OURS}. "
                      "Update TubeKit on RETUBED's Mods page first to keep 9.0.0.", out)
        self.assertEqual(out[-1], "Nothing was changed.")
        self.assertEqual(len(asked), 1)
        self.assertTrue(os.path.isdir(c))
        self.assertIsNone(self.entry(dest))
        self.assertEqual(self.bin.calls, [])

    def test_no_and_an_empty_answer_change_nothing(self):
        for answer in ("n", "", "  ", "maybe"):
            with self.subTest(answer=answer):
                dest = self.project(name="Ask " + str(len(answer)) + answer.strip(), entry=None)
                c = self.copy(os.path.join(dest, "Assets", "com.retubed.tubekit"))
                before = self.manifest(dest)
                code, out, _ = self.run_update(dest, answer=answer)
                self.assertEqual(out[-1], "Nothing was changed.")
                self.assertEqual(self.manifest(dest), before)
                self.assertTrue(os.path.isdir(c))

    def test_closed_input_is_no(self):
        dest = self.project(entry=None)
        c = self.copy(os.path.join(dest, "Assets", "com.retubed.tubekit"))

        def ask(q):
            raise EOFError
        out = []
        self.assertEqual(unitynew.update(dest, package=PACKAGE, ask=ask, say=out.append, recycler=self.bin), 0)
        self.assertEqual(out[-1], "Nothing was changed.")
        self.assertTrue(os.path.isdir(c))

    def test_an_edited_copy_goes_to_the_recycle_bin(self):
        dest = self.project(entry=None)
        c = self.copy(os.path.join(dest, "Assets", "com.retubed.tubekit"))
        with open(os.path.join(c, "Editor", "MyOwnChange.cs"), "w", encoding="utf-8") as f:
            f.write("// the maker's own line\n")
        code, out, _ = self.run_update(dest)
        self.assertIn(f"{c} is in the Recycle Bin.", out)
        went = os.path.join(self.bin.folder, f"1_0_{os.path.basename(c)}")
        self.assertTrue(os.path.isfile(os.path.join(went, "Editor", "MyOwnChange.cs")), "moved whole, never deleted")

    def test_scripts_with_other_ids_are_refused(self):
        dest = self.project(entry=None)
        c = self.copy(os.path.join(dest, "Assets", "com.retubed.tubekit"), same_ids=False)
        before = self.manifest(dest)
        with self.assertRaises(ToolError) as cm:
            self.run_update(dest)
        self.assertEqual(str(cm.exception), f"The scripts in {c} have other IDs than RETUBED's copy, and your items may use "
                         "them, so TubeKit leaves this project as it is. Make a new project with New Unity Project.cmd and "
                         "move your items into it.")
        self.assertEqual(self.manifest(dest), before)
        self.assertTrue(os.path.isdir(c))

    def test_a_failed_recycle_puts_the_manifest_back(self):
        dest = self.project(entry=None)
        c = self.copy(os.path.join(dest, "Assets", "com.retubed.tubekit"))
        before = self.manifest(dest)
        with self.assertRaises(ToolError) as cm:
            self.run_update(dest, recycler=Recycler(self.bin.folder, fail=True))
        self.assertEqual(str(cm.exception), f"{c} could not go to the Recycle Bin. Close the programs that use it and try "
                         "again. Packages\\manifest.json is as it was.")
        self.assertEqual(self.manifest(dest), before)
        self.assertTrue(os.path.isdir(c))

    def test_nothing_outside_assets_and_packages_moves(self):
        dest = self.project(entry=None)
        stray = self.copy(os.path.join(dest, "ProjectSettings", "com.retubed.tubekit"))
        lib = self.copy(os.path.join(dest, "Library", "PackageCache", "com.retubed.tubekit@1"))
        nested = self.copy(os.path.join(dest, "Packages", "Folder", "com.retubed.tubekit"))
        self.assertEqual(unitynew.find_copies(dest, PACKAGE), [])
        code, out, _ = self.run_update(dest)
        self.assertTrue(os.path.isdir(stray) and os.path.isdir(lib) and os.path.isdir(nested))
        self.assertEqual(self.bin.calls, [[]])

    def test_messages_follow_the_text_rules(self):
        import inspect
        src = inspect.getsource(unitynew.update)
        for s in (";", " - ", " \u2022 "):
            self.assertNotIn(s, "".join(x for x in src.split('"')[1::2]), s)

    def test_command_line(self):
        dest = self.project(entry=None)
        import contextlib
        import io
        import tubekit
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = tubekit.main(["unity-update", dest, "--package", PACKAGE, "--yes"])
        self.assertEqual(code, 0, out.getvalue())
        self.assertEqual(self.entry(dest), self.want(dest))
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = tubekit.main(["unity-update", os.path.join(self.tmp, "nope"), "--package", PACKAGE])
        self.assertEqual(code, 2)
        self.assertIn("is not a Unity project.", out.getvalue())


def python_dir():
    """a RETUBED folder whose own Python runs the .cmd: TUBEKIT_RETUBED's"""
    r = os.environ.get("TUBEKIT_RETUBED")
    return r if r and os.path.isfile(os.path.join(r, "app", "python", "python.exe")) else None


@unittest.skipUnless(sys.platform == "win32" and python_dir(), "needs Windows' cmd and TUBEKIT_RETUBED with RETUBED's Python")
class UpdateCmdTest(unittest.TestCase):
    """the .cmd as Windows runs it: TubeKit's folder and the project both in folders whose names hold spaces, an
    ampersand, and parentheses, the path given by a drop (the first argument) and typed at the prompt"""

    @classmethod
    def setUpClass(cls):
        cls.tmp, cls.cleanup = _env.temp("tk_unity_update_cmd_")
        kit = os.path.join(cls.tmp, "Kit & (Copy)", "H3VR2-TubeKit")
        shutil.copytree(os.path.join(_env.ROOT, "tools"), os.path.join(kit, "tools"),
                        ignore=shutil.ignore_patterns("__pycache__", "*.pyc", "gameapi", "docs"))
        os.makedirs(os.path.join(kit, "unity"))
        shutil.copytree(PACKAGE, os.path.join(kit, "unity", unitynew.PACKAGE), ignore=shutil.ignore_patterns("Documentation~"))
        shutil.copy2(CMD, kit)
        cls.kit = kit
        cls.cmd = os.path.join(kit, os.path.basename(CMD))

    @classmethod
    def tearDownClass(cls):
        cls.cleanup()

    def project(self, name):
        dest = os.path.join(self.tmp, name)
        for d in ("Assets", "ProjectSettings", "Packages"):
            os.makedirs(os.path.join(dest, d))
        with open(os.path.join(dest, "Packages", "manifest.json"), "w", encoding="utf-8") as f:
            json.dump({"dependencies": {unitynew.PACKAGE: "file:../../Gone/com.retubed.tubekit"}}, f)
        return dest

    def run_cmd(self, line, stdin):
        env = dict(os.environ, TUBEKIT_RETUBED=python_dir())
        return subprocess.run(line, input=stdin, capture_output=True, encoding="utf-8", errors="replace", env=env,
                              shell=False, cwd=self.tmp, timeout=120)

    def check(self, dest, p):
        out = p.stdout + p.stderr
        self.assertIn(f"Unity project: {dest}", out)
        self.assertIn("Packages\\manifest.json now names TubeKit for Unity in RETUBED.", out)
        with open(os.path.join(dest, "Packages", "manifest.json"), encoding="utf-8") as f:
            ref = json.load(f)["dependencies"][unitynew.PACKAGE]
        target = os.path.normpath(os.path.join(dest, "Packages", ref[len("file:"):]))
        self.assertEqual(os.path.normcase(target), os.path.normcase(os.path.join(self.kit, "unity", unitynew.PACKAGE)))

    def test_dropped_on_the_file(self):
        dest = self.project("Dropped & (My) Project")
        # as Explorer starts a file something is dropped on: cmd /c with the whole line in quotes
        p = self.run_cmd(f'cmd /s /c ""{self.cmd}" "{dest}""', "Y\n\n")
        self.check(dest, p)

    def test_typed_at_the_prompt(self):
        """typed (or dropped onto the window) at the prompt, in quotes. set /p takes all of a pipe's input at once, so the
        project is one that needs no answer: one already on the package in TubeKit's folder"""
        dest = self.project("Typed & (My) Project")
        with open(os.path.join(dest, "Packages", "manifest.json"), "w", encoding="utf-8") as f:
            json.dump({"dependencies": {unitynew.PACKAGE: unitynew.file_reference(
                os.path.join(self.kit, "unity", unitynew.PACKAGE), os.path.join(dest, "Packages"))}}, f)
        p = self.run_cmd(f'cmd /s /c ""{self.cmd}""', f'"{dest}"\n')
        out = p.stdout + p.stderr
        self.assertIn("The Unity project's folder, the one you open in Unity Hub: ", out)
        self.assertIn(f"Unity project: {dest}", out)
        self.assertIn("This project already uses TubeKit for Unity from RETUBED. Nothing was changed.", out)


if __name__ == "__main__":
    unittest.main()
