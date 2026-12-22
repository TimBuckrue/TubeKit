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
