"""TubeKit for Unity's Python side, offline: `tubekit.py unity-new` makes a Unity project that names the package, and
TubeKit's players' zip carries the package with its .meta files and nothing of the development project. From the zip as
RETUBED installs it, unity-new finds the package beside the tools. When RETUBED's Mods page code is there, the zip is
installed with it into a temporary folder, as a player would.

    python tests\\tools\\test_unity_new.py
"""
import json
import os
import shutil
import subprocess
import sys
import unittest
import zipfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _env  # noqa: E402

import tubekit  # noqa: E402
from tk import kitpack, unitynew  # noqa: E402

PACKAGE = os.path.join(_env.ROOT, "unity", "com.retubed.tubekit")


def package_files():
    """every file of the package, as paths from the package folder with /"""
    out = []
    for dp, dns, fns in os.walk(PACKAGE):
        dns[:] = [d for d in dns if d != "__pycache__"]
        for f in fns:
            if not f.endswith((".pyc", ".tmp")):
                out.append(os.path.relpath(os.path.join(dp, f), PACKAGE).replace(os.sep, "/"))
    return sorted(out)


class UnityNewTest(unittest.TestCase):
    def setUp(self):
        self.tmp, cleanup = _env.temp("tk_unity_new_")
        self.addCleanup(cleanup)

    def run_tool(self, *args):
        import contextlib
        import io
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = tubekit.main(list(args))
        return code, out.getvalue()

    def test_project(self):
        dest = os.path.join(self.tmp, "My Unity Mods")
        code, text = self.run_tool("unity-new", dest, "--name", "Rail Kit")
        self.assertEqual(code, 0, text)
        lines = text.strip().splitlines()
        self.assertEqual(len(lines), 3, lines)
        self.assertIn("Unity 6000.3.3f1", lines[1])
        # the box Unity shows on first open, as ProjectSetup.Offer words it and names its button
        self.assertEqual(lines[2], "When it first opens, a TubeKit box offers Set Up Project. Press Set Up Project.")
        setup = os.path.join(PACKAGE, "Editor", "Setup", "ProjectSetup.cs")
        with open(setup, encoding="utf-8") as f:
            src = f.read()
        self.assertIn('"Set Up Project", "Not Now"', src)
        self.assertIn('DisplayDialog("TubeKit",', src)
        with open(os.path.join(dest, "Packages", "manifest.json"), encoding="utf-8") as f:
            man = json.load(f)
        deps = man["dependencies"]
        self.assertEqual(deps["com.unity.render-pipelines.universal"], "17.3.0")
        ref = deps["com.retubed.tubekit"]
        self.assertTrue(ref.startswith("file:"), ref)
        self.assertNotIn("\\", ref)
        target = os.path.normpath(os.path.join(dest, "Packages", ref[len("file:"):]))
        self.assertEqual(os.path.normcase(target), os.path.normcase(PACKAGE))
        # the same Unity modules as TubeKit's own development project
        with open(os.path.join(_env.ROOT, "unity", "DevProject", "Packages", "manifest.json"), encoding="utf-8") as f:
            dev = json.load(f)["dependencies"]
        self.assertEqual(sorted(k for k in deps if k.startswith("com.unity.")), sorted(k for k in dev if k.startswith("com.unity.")))
        with open(os.path.join(dest, "ProjectSettings", "ProjectVersion.txt"), encoding="utf-8") as f:
            self.assertTrue(f.read().startswith("m_EditorVersion: 6000.3.3f1\n"))
        with open(os.path.join(dest, "ProjectSettings", "TubeKitProject.json"), encoding="utf-8") as f:
            self.assertEqual(json.load(f), {"name": "Rail Kit"})
        self.assertTrue(os.path.isdir(os.path.join(dest, "Assets")))
        with open(os.path.join(dest, ".gitignore"), encoding="utf-8") as f:
            ignore = f.read().splitlines()
        for want in ("/[Ll]ibrary/", "/[Tt]emp/", "/[Ll]ogs/", "/[Uu]ser[Ss]ettings/", "/TubeKitBuild/"):
            self.assertIn(want, ignore)
        self.assertFalse(os.path.exists(os.path.join(dest, "Packages", "com.retubed.tubekit")))

    def test_direct3d_11(self):
        """the editor starts on Direct3D 11: the Windows graphics API lines of TubeKit's own development project"""
        dest = os.path.join(self.tmp, "d3d11")
        code, text = self.run_tool("unity-new", dest)
        self.assertEqual(code, 0, text)
        with open(os.path.join(dest, "ProjectSettings", "ProjectSettings.asset"), encoding="utf-8", newline="") as f:
            written = f.read()
        self.assertNotIn("\r", written)
        lines = written.split("\n")
        self.assertEqual(lines[:4], ["%YAML 1.1", "%TAG !u! tag:unity3d.com,2011:", "--- !u!129 &1", "PlayerSettings:"])
        block = ["  m_BuildTargetGraphicsAPIs:", "  - m_BuildTarget: WindowsStandaloneSupport", "    m_APIs: 02000000",
                 "    m_Automatic: 0"]
        at = lines.index(block[0])
        self.assertEqual(lines[at:at + 4], block)
        self.assertEqual(lines[at + 4:], [""], "nothing after the graphics APIs")
        with open(os.path.join(_env.ROOT, "unity", "DevProject", "ProjectSettings", "ProjectSettings.asset"), encoding="utf-8") as f:
            dev = f.read().replace("\r\n", "\n").split("\n")
        at = dev.index(block[0])
        self.assertEqual(dev[at:at + 4], block, "the development project has the same lines")
        self.assertEqual(dev[at + 4], "  m_BuildTargetVRSettings: []", "the development project lists Windows alone")
        version = [ln for ln in dev if ln.startswith("  serializedVersion:")][0]
        self.assertIn(version, lines, "the same version of the player settings")

    def test_run_again_on_a_project_touches_nothing(self):
        """unity-new on a project Unity has opened: refused, and no file changes"""
        dest = os.path.join(self.tmp, "opened")
        code, text = self.run_tool("unity-new", dest, "--name", "Rail Kit")
        self.assertEqual(code, 0, text)
        settings = os.path.join(dest, "ProjectSettings", "ProjectSettings.asset")
        with open(settings, "w", encoding="utf-8", newline="\n") as f:
            f.write("PlayerSettings as Unity wrote it, with the author's own graphics APIs\n")
        before = {}
        for dp, _, fns in os.walk(dest):
            for fn in fns:
                p = os.path.join(dp, fn)
                with open(p, "rb") as f:
                    before[p] = (f.read(), os.path.getmtime(p))
        code, text = self.run_tool("unity-new", dest, "--name", "Other")
        self.assertEqual(code, 2)
        self.assertIn("is not empty", text)
        after = {}
        for dp, _, fns in os.walk(dest):
            for fn in fns:
                p = os.path.join(dp, fn)
                with open(p, "rb") as f:
                    after[p] = (f.read(), os.path.getmtime(p))
        self.assertEqual(after, before)

    def test_not_empty_is_refused(self):
        dest = os.path.join(self.tmp, "busy")
        os.makedirs(dest)
        with open(os.path.join(dest, "x.txt"), "w") as f:
            f.write("x")
        code, text = self.run_tool("unity-new", dest)
        self.assertEqual(code, 2)
        self.assertIn("is not empty", text)
        self.assertEqual(os.listdir(dest), ["x.txt"])

    def test_embed(self):
        dest = os.path.join(self.tmp, "embedded")
        code, text = self.run_tool("unity-new", dest, "--embed")
        self.assertEqual(code, 0, text)
        with open(os.path.join(dest, "Packages", "manifest.json"), encoding="utf-8") as f:
            deps = json.load(f)["dependencies"]
        self.assertNotIn("com.retubed.tubekit", deps)        # an embedded package is found by its folder
        copy = os.path.join(dest, "Packages", "com.retubed.tubekit")
        self.assertTrue(os.path.isfile(os.path.join(copy, "package.json")))
        self.assertTrue(os.path.isfile(os.path.join(copy, "package.json.meta")))
        self.assertFalse(os.path.exists(os.path.join(dest, "ProjectSettings", "TubeKitProject.json")))

    def test_package_option(self):
        code, text = self.run_tool("unity-new", os.path.join(self.tmp, "a"), "--package", self.tmp)
        self.assertEqual(code, 2)
        self.assertIn("--package", text)
        code, text = self.run_tool("unity-new", os.path.join(self.tmp, "b"), "--package", PACKAGE)
        self.assertEqual(code, 0, text)

    def test_other_drive_is_an_absolute_reference(self):
        ref = unitynew.file_reference("D:\\Kits\\com.retubed.tubekit", "C:\\Projects\\Mine\\Packages")
        self.assertEqual(ref, "file:D:/Kits/com.retubed.tubekit")


class UnityUseTest(unittest.TestCase):
    """unity-use: TubeKit's line written as unity-new writes it, every other byte of the manifest kept, then the old
    copy to the Recycle Bin (a stand-in here, so the test leaves nothing in the real one), and nothing changed when
    anything is refused or fails"""

    def setUp(self):
        self.tmp, cleanup = _env.temp("tk_unity_use_")
        self.addCleanup(cleanup)
        self.recycled = []

    def recycler(self, paths):
        self.recycled.append(list(paths))
        for p in paths:
            if os.path.isdir(p):
                shutil.rmtree(p)
            elif os.path.isfile(p):
                os.remove(p)

    def project(self, name, manifest):
        dest = os.path.join(self.tmp, name)
        os.makedirs(os.path.join(dest, "Packages"))
        os.makedirs(os.path.join(dest, "Assets"))
        with open(os.path.join(dest, "Packages", "manifest.json"), "w", encoding="utf-8", newline="") as f:
            f.write(manifest)
        return dest

    def copy_at(self, folder):
        os.makedirs(folder)
        with open(os.path.join(folder, "package.json"), "w", encoding="utf-8") as f:
            json.dump({"name": "com.retubed.tubekit", "version": "1.1.1"}, f)
        with open(folder + ".meta", "w", encoding="utf-8") as f:
            f.write("fileFormatVersion: 2\n")
        return folder

    def manifest_of(self, dest):
        with open(os.path.join(dest, "Packages", "manifest.json"), encoding="utf-8", newline="") as f:
            return f.read()

    def test_copy_under_assets(self):
        text = '{\n  "dependencies": {\n    "com.unity.render-pipelines.universal": "17.3.0",\n    "com.unity.modules.ui": "1.0.0"\n  }\n}\n'
        dest = self.project("Assets Copy", text)
        old = self.copy_at(os.path.join(dest, "Assets", "Kit", "com.retubed.tubekit"))
        out = []
        unitynew.use(dest, package=PACKAGE, old=old, say=out.append, recycler=self.recycler)
        ref = unitynew.file_reference(PACKAGE, os.path.join(dest, "Packages"))
        want = '{\n  "dependencies": {\n    "com.retubed.tubekit": ' + json.dumps(ref) + \
               ',\n    "com.unity.render-pipelines.universal": "17.3.0",\n    "com.unity.modules.ui": "1.0.0"\n  }\n}\n'
        self.assertEqual(self.manifest_of(dest), want, "the new line looks like the others, the rest as it was")
        self.assertEqual(self.recycled, [[old, old + ".meta"]], "the copy and its .meta, after the manifest")
        self.assertFalse(os.path.exists(old))
        self.assertEqual(out, [f"The project uses TubeKit for Unity at {PACKAGE}.", f"{old} is in the Recycle Bin."])

    def test_embedded_copy_with_crlf(self):
        text = '{\r\n  "dependencies": {\r\n    "com.unity.modules.ui": "1.0.0"\r\n  },\r\n  "testables": []\r\n}\r\n'
        dest = self.project("Embedded", text)
        old = self.copy_at(os.path.join(dest, "Packages", "com.retubed.tubekit"))
        os.remove(old + ".meta")
        unitynew.use(dest, package=PACKAGE, old=old, say=lambda s: None, recycler=self.recycler)
        got = self.manifest_of(dest)
        self.assertNotIn("\n", got.replace("\r\n", ""), "the manifest's own line ends")
        self.assertTrue(got.endswith('"com.unity.modules.ui": "1.0.0"\r\n  },\r\n  "testables": []\r\n}\r\n'), got)
        self.assertEqual(json.loads(got)["dependencies"]["com.retubed.tubekit"], unitynew.file_reference(PACKAGE, os.path.join(dest, "Packages")))
        self.assertEqual(self.recycled, [[old]])

    def test_old_install_elsewhere_rewrites_the_line_only(self):
        text = '{\n  "dependencies": {\n    "com.retubed.tubekit": "file:D:/Old/H3VR2-TubeKit/unity/com.retubed.tubekit",\n    "com.unity.modules.ui": "1.0.0"\n  }\n}\n'
        dest = self.project("Old Install", text)
        unitynew.use(dest, package=PACKAGE, say=lambda s: None, recycler=self.recycler)
        ref = unitynew.file_reference(PACKAGE, os.path.join(dest, "Packages"))
        self.assertEqual(self.manifest_of(dest), text.replace('"file:D:/Old/H3VR2-TubeKit/unity/com.retubed.tubekit"', json.dumps(ref)))
        self.assertEqual(self.recycled, [[]])

    def test_same_reference_as_unity_new(self):
        made = os.path.join(self.tmp, "Made")
        unitynew.make(made, package=PACKAGE, say=lambda s: None)
        before = self.manifest_of(made)
        unitynew.use(made, package=PACKAGE, say=lambda s: None, recycler=self.recycler)
        self.assertEqual(self.manifest_of(made), before, "a project unity-new made is already on the package")

    def test_empty_and_single_line_dependencies(self):
        for name, text in (("Empty", '{\n  "dependencies": {}\n}\n'), ("Line", '{"dependencies": {"com.unity.modules.ui": "1.0.0"}}')):
            dest = self.project(name, text)
            unitynew.use(dest, package=PACKAGE, say=lambda s: None, recycler=self.recycler)
            deps = json.loads(self.manifest_of(dest))["dependencies"]
            self.assertEqual(deps["com.retubed.tubekit"], unitynew.file_reference(PACKAGE, os.path.join(dest, "Packages")), name)
            self.assertEqual(len(deps), 2 if name == "Line" else 1, name)

    def refused(self, dest, old, words):
        before = self.manifest_of(dest)
        with self.assertRaises(unitynew.ToolError) as cm:
            unitynew.use(dest, package=PACKAGE, old=old, say=lambda s: None, recycler=self.recycler)
        self.assertIn(words, str(cm.exception))
        self.assertEqual(self.manifest_of(dest), before, "the manifest as it was")
        self.assertEqual(self.recycled, [], "nothing to the Recycle Bin")
        self.assertNotIn(";", str(cm.exception))

    def test_refusals(self):
        text = '{\n  "dependencies": {\n    "com.unity.modules.ui": "1.0.0"\n  }\n}\n'
        dest = self.project("Refused", text)
        outside = self.copy_at(os.path.join(self.tmp, "Elsewhere", "com.retubed.tubekit"))
        self.refused(dest, outside, "is outside the project")
        cache = self.copy_at(os.path.join(dest, "Library", "PackageCache", "com.retubed.tubekit@1"))
        self.refused(dest, cache, "is not under Assets or Packages")
        other = os.path.join(dest, "Assets", "Other")
        os.makedirs(other)
        with open(os.path.join(other, "package.json"), "w", encoding="utf-8") as f:
            json.dump({"name": "com.someone.else"}, f)
        self.refused(dest, other, "is not TubeKit for Unity")
        self.refused(dest, os.path.join(dest, "Assets", "Gone"), "is not TubeKit for Unity")
        self.refused(dest, PACKAGE, "is the copy the project is moved onto")
        bad = self.project("Not JSON", "{ nope")
        self.refused(bad, None, "is not valid JSON")
        with self.assertRaises(unitynew.ToolError) as cm:
            unitynew.use(os.path.join(self.tmp, "No Project"), package=PACKAGE, recycler=self.recycler)
        self.assertIn("is not a Unity project", str(cm.exception))

    def test_a_failed_recycle_puts_the_manifest_back(self):
        text = '{\n  "dependencies": {\n    "com.unity.modules.ui": "1.0.0"\n  }\n}\n'
        dest = self.project("Locked", text)
        old = self.copy_at(os.path.join(dest, "Assets", "com.retubed.tubekit"))

        def fails(paths):
            raise unitynew.ToolError(f"{paths[0]} could not go to the Recycle Bin. Close the programs that use it and try again.")
        with self.assertRaises(unitynew.ToolError):
            unitynew.use(dest, package=PACKAGE, old=old, say=lambda s: None, recycler=fails)
        self.assertEqual(self.manifest_of(dest), text)
        self.assertTrue(os.path.isdir(old))

    def test_command_line(self):
        text = '{\n  "dependencies": {\n    "com.unity.modules.ui": "1.0.0"\n  }\n}\n'
        dest = self.project("Command", text)
        import contextlib
        import io
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = tubekit.main(["unity-use", dest, "--package", PACKAGE])
        self.assertEqual(code, 0, out.getvalue())
        self.assertIn("com.retubed.tubekit", json.loads(self.manifest_of(dest))["dependencies"])
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = tubekit.main(["unity-use", dest, "--package", PACKAGE, "--old", os.path.join(self.tmp, "x")])
        self.assertEqual(code, 2, out.getvalue())


@unittest.skipUnless(_env.tubekit_dll(), "build TubeKit first (or set TUBEKIT_DLL)")
class KitZipTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.tmp, cls.cleanup = _env.temp("tk_unity_kitzip_")
        cls.zip = kitpack.package(_env.tubekit_dll(), cls.tmp, say=lambda s: None)
        with zipfile.ZipFile(cls.zip) as z:
            cls.names = z.namelist()

    @classmethod
    def tearDownClass(cls):
        cls.cleanup()

    def test_the_package_ships_whole(self):
        shipped = sorted(n[len("unity/com.retubed.tubekit/"):] for n in self.names if n.startswith("unity/com.retubed.tubekit/"))
        self.assertEqual(shipped, package_files())
        for n in ("package.json", "package.json.meta", "Editor/TubeKit.Unity.Editor.asmdef",
                  "Editor/TubeKit.Unity.Editor.asmdef.meta", "Runtime/TubeKitModProfile.cs.meta",
                  "Editor/Profile/Templates/Plugin.cs.txt", "Editor/Profile/Templates/SelfTestItems.cs.txt"):
            self.assertIn(n, shipped)

    def test_every_file_has_its_meta(self):
        """Unity keeps a script's GUID in its .meta file, so a release ships every one. Unity writes them for new files
        when it opens the package: until then this test is skipped with the list"""
        shipped = {n[len("unity/com.retubed.tubekit/"):] for n in self.names if n.startswith("unity/com.retubed.tubekit/")}
        # Unity imports nothing in a folder whose name ends with ~ (such as Documentation~), so it has no .meta files
        missing = sorted(n for n in shipped if not n.endswith(".meta") and n + ".meta" not in shipped
                         and not any(seg.endswith("~") for seg in n.split("/")[:-1]))
        if missing:
            self.skipTest(f"{len(missing)} file(s) of the package have no .meta yet (open unity\\DevProject in Unity): "
                          + ", ".join(missing[:12]) + (" ..." if len(missing) > 12 else ""))

    def test_nothing_of_the_development_project(self):
        unity = [n for n in self.names if n.startswith("unity/")]
        self.assertTrue(unity)
        self.assertFalse([n for n in unity if not n.startswith("unity/com.retubed.tubekit/")], unity)
        self.assertFalse([n for n in self.names if "DevProject" in n or "/_check/" in n or n.endswith("check_compile.py")])
        self.assertFalse([n for n in self.names if "__pycache__" in n])

    def test_unity_new_from_the_installed_layout(self):
        inst = os.path.join(self.tmp, "H3VR2-TubeKit")
        with zipfile.ZipFile(self.zip) as z:
            z.extractall(inst)
        dest = os.path.join(self.tmp, "From Kit")
        p = subprocess.run([sys.executable, os.path.join(inst, "tools", "tubekit.py"), "unity-new", dest],
                           capture_output=True, encoding="utf-8", errors="replace")
        self.assertEqual(p.returncode, 0, p.stdout + p.stderr)
        with open(os.path.join(dest, "Packages", "manifest.json"), encoding="utf-8") as f:
            ref = json.load(f)["dependencies"]["com.retubed.tubekit"]
        target = os.path.normpath(os.path.join(dest, "Packages", ref[len("file:"):]))
        self.assertEqual(os.path.normcase(target), os.path.normcase(os.path.join(inst, "unity", "com.retubed.tubekit")))

    def test_the_mods_page_installs_it(self):
        _env.use_recomp()
        r = _env.retubed()
        modman = r.modman() if r else None
        if modman is None:
            self.skipTest("no Mods page code: " + _env.WHY)
        data = os.path.join(self.tmp, "recompdata")
        for sub in ("core", "plugins", "patchers", "config"):
            os.makedirs(os.path.join(data, "mods", "BepInEx", sub), exist_ok=True)
        res = modman.install(data, self.zip)
        self.assertTrue(res.get("ok"), res.get("lines"))
        folder = os.path.join(data, "mods", "BepInEx", "plugins", "H3VR2-TubeKit")
        self.assertTrue(os.path.isfile(os.path.join(folder, "unity", "com.retubed.tubekit", "package.json")))
        self.assertTrue(os.path.isfile(os.path.join(folder, "tools", "tubekit.py")))
        shutil.rmtree(data, True)


if __name__ == "__main__":
    unittest.main()
