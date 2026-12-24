"""TubeKit for Unity's code templates, offline: every template the generated code names is a file of the package with
its .meta, so Unity imports it and TubeKit's zip carries it (tests\\tools\\test_unity_new.py checks the zip carries
the whole package), and the folder holds no template the code no longer names. PackageCopy.AllTemplates lists the
same ten the build reads.

    python tests\\tools\\test_templates_shipped.py
"""
import os
import re
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _env  # noqa: E402

PROFILE = os.path.join(_env.ROOT, "unity", "com.retubed.tubekit", "Editor", "Profile")
TEMPLATES = os.path.join(PROFILE, "Templates")


def read(name):
    with open(os.path.join(PROFILE, name), encoding="utf-8") as f:
        return f.read()


class TemplatesShippedTest(unittest.TestCase):
    def setUp(self):
        src = read("ModSource.cs")
        # internal const string XTemplate = "Name.cs.txt"
        self.named = dict(re.findall(r'(\w+Template)\s*=\s*"([^"]+\.cs\.txt)"', src))

    def test_every_named_template_is_a_file_with_its_meta(self):
        self.assertEqual(len(self.named), 10, self.named)
        for const, name in sorted(self.named.items()):
            self.assertTrue(os.path.isfile(os.path.join(TEMPLATES, name)), f"{const}: {name} is missing")
            self.assertTrue(os.path.isfile(os.path.join(TEMPLATES, name + ".meta")), f"{name} has no .meta")

    def test_no_template_the_code_does_not_name(self):
        files = sorted(f for f in os.listdir(TEMPLATES) if f.endswith(".cs.txt"))
        self.assertEqual(files, sorted(self.named.values()))

    def test_package_copy_lists_the_same_ten(self):
        src = read("PackageCopy.cs")
        block = re.search(r"AllTemplates\s*=\s*\{(.*?)\};", src, re.S).group(1)
        listed = re.findall(r"ModSource\.(\w+Template)", block)
        self.assertEqual(sorted(listed), sorted(self.named))

    def test_the_build_reads_templates_from_this_copy_only(self):
        """the hard-coded Packages path is gone: a copy under Assets is read, and a second copy is never read"""
        for name in ("ModSource.cs", "PackageCopy.cs", "ModBuild.cs"):
            self.assertNotIn("Packages/com.retubed.tubekit/Editor/Profile/Templates", read(name), name)


if __name__ == "__main__":
    unittest.main()
