"""Offline checks of words a beginner reads in TubeKit for Unity, read from the package's sources. Nothing starts Unity:
the behavior itself is tested in the editor by unity\\DevProject\\Assets\\TubeKitTests\\Editor\\BeginnerFixesTests.cs.

    python tests\\unity\\test_unity_wording.py

- One name per step: the build button's choices and every message about a step come from StepTools.StepName, which
  names a step as its button does, and the docs quote the messages as the window writes them.
- The content list's refresh says what it does and how long it takes, and no page says "about 20 seconds".
- The checklist's content list line has Refresh, and the line names an older game build.
- The VendO line and the plugin's log line say the VendO is the sandbox levels'.
- TubeKit > Documentation opens the weenies index and TubeKit > Unity Manual opens UNITY.md, both in the repository.
- The starters select the prefab, and a scene copy with changes has Apply to Prefab and Revert.
- The game build TubeKit is made for is the one RETUBED 0.3.0 runs: v200609 (Update 3 - Meatmas).
"""
import os
import re
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
EDITOR = os.path.join(ROOT, "unity", "com.retubed.tubekit", "Editor")
DOCS = os.path.join(ROOT, "docs")


def src(*parts):
    with open(os.path.join(EDITOR, *parts), encoding="utf-8") as f:
        return f.read()


def doc(*parts):
    with open(os.path.join(DOCS, *parts), encoding="utf-8") as f:
        return f.read()


class Steps(unittest.TestCase):
    def test_one_name_per_step(self):
        s = src("UI", "StepTools.cs")
        self.assertIn('case ModStep.Install: return "Build and Install";', s)
        self.assertIn('default: return "Test in Game";', s)
        w = src("UI", "TubeKitWindow.cs")
        self.assertNotIn("ButtonName(", w, "one list of names: StepTools.StepName")
        self.assertIn("new GUIContent(StepTools.StepName(ModStep.Install))", w)
        self.assertIn('Append(name + " stopped: "', w)
        self.assertIn("string name = StepTools.StepName(step);", w)

    def test_docs_quote_the_messages(self):
        for page in (os.path.join("weenies", "start-first-mod.md"), os.path.join("weenies", "start-tubekit-window.md")):
            text = doc(page)
            self.assertNotRegex(text, r"`Install, \d+ s`", page)
            self.assertNotIn("`Install stopped:", text, page)
        self.assertIn("`Build and Install stopped: 1 error. Fix them and try again.`", doc("weenies", "start-first-mod.md"))


class ContentRefresh(unittest.TestCase):
    def test_the_dialog_and_the_line(self):
        s = src("UI", "StepTools.cs")
        m = re.search(r'internal const string Text = "([^"]+)";', s)
        self.assertTrue(m)
        self.assertIn("prefabs", m.group(1))
        self.assertIn("about half a minute, at most 15 minutes", m.group(1))
        w = src("UI", "TubeKitWindow.cs")
        self.assertNotIn("about 20 seconds", w)
        self.assertIn("DisplayDialog(ContentRefresh.Title, ContentRefresh.Text,", w)
        # the dialog's limit is the command's own: tubekit.py content stops the game at 900 s
        with open(os.path.join(ROOT, "tools", "tubekit.py"), encoding="utf-8") as f:
            tool = f.read()
        self.assertRegex(tool, r'sub\.add_parser\("content".*?\n(?:.*\n){0,8}?.*--timeout", type=float, default=900')
        for dirpath, _, files in os.walk(DOCS):
            for f in files:
                if f.endswith(".md"):
                    with open(os.path.join(dirpath, f), encoding="utf-8") as fh:
                        self.assertNotIn("about 20 seconds", fh.read(), os.path.join(dirpath, f))

    def test_refresh_on_the_checklist_and_the_build_stamp(self):
        w = src("UI", "TubeKitWindow.cs")
        self.assertIn("ContentList.ChecklistLine(contentCount, contentBuild, retubedBuild, out bool old)", w)
        self.assertIn('Row(old ? Mark.Warning : Mark.Ok, line, toolsOk ? "Refresh" : null, AskRefreshContent);', w)
        m = src("Profile", "ModBuild.cs")
        self.assertIn('doc.Get("game")', m)
        self.assertIn('", from game build " + listedOn.Trim() + ". RETUBED now has " + retubedRuns.Trim() + "."', m)


class Vendo(unittest.TestCase):
    def test_the_line_says_sandbox_levels(self):
        s = src("UI", "ListFields.cs")
        self.assertIn('" in sandbox levels" + how + hubPlaces + "."', s)
        self.assertNotIn('return "Listed in Tools and Toys.";', s)
        self.assertIn(", and in the Hub and the Facility from level ", s)
        p = src("Profile", "Templates", "Plugin.cs.txt")
        self.assertIn('" items in the VendO in sandbox levels."', p)
        self.assertIn("4 of 4 items in the VendO in sandbox levels.", doc("weenies", "start-first-mod.md"))
        self.assertIn('"Listed in Tools and Toys in sandbox levels."', doc("weenies", "start-first-mod.md"))


class Documentation(unittest.TestCase):
    def test_menu_pages_exist(self):
        s = src("UI", "Menus.cs")
        guide = re.search(r'GuidePage = "([^"]+)"', s).group(1)
        manual = re.search(r'ManualPage = "([^"]+)"', s).group(1)
        self.assertTrue(os.path.isfile(os.path.join(DOCS, *guide.split("/"))), guide)
        self.assertTrue(os.path.isfile(os.path.join(DOCS, *manual.split("/"))), manual)
        self.assertIn('[MenuItem("TubeKit/Documentation", false, 60)]', s)
        self.assertIn('[MenuItem("TubeKit/Unity Manual", false, 61)]', s)


class SceneCopies(unittest.TestCase):
    def test_starters_select_the_prefab(self):
        s = src("UI", "Starters.cs")
        self.assertIn("SelectMade(instance, asset);", s)
        self.assertNotIn("Selection.activeGameObject = instance;\n            EditorGUIUtility.PingObject(asset);", s)

    def test_the_check_and_its_buttons(self):
        s = src("Export", "SceneCopies.cs")
        self.assertIn('ApplyLabel = "Apply to Prefab", RevertLabel = "Revert"', s)
        self.assertIn("has changes its prefab does not have. Only the prefab goes into the mod.", s)
        v = src("UI", "IssueView.cs")
        self.assertIn("FixButton(issue.Fix2Label, issue.Fix2, afterFix, window);", v)
        w = src("UI", "TubeKitWindow.cs")
        self.assertEqual(w.count("SceneCopies.Check(LiveItems())"), 3, "the fast checks, Check, and before a step")
        self.assertIn("SceneCopies.Of(item.gameObject)", src("UI", "ItemEditor.cs"))


class GameBuild(unittest.TestCase):
    def test_made_for_v200609(self):
        with open(os.path.join(ROOT, "src", "Core", "TubeKitInfo.cs"), encoding="utf-8") as f:
            info = f.read()
        self.assertIn('BuiltForGameBuild = "v200609"', info)
        self.assertIn('MinRetubed = "0.3.0"', info)
        with open(os.path.join(ROOT, "tests", "api", "TubeKit.api.txt"), encoding="utf-8") as f:
            api = f.read()
        self.assertIn('BuiltForGameBuild = "v200609"', api)


if __name__ == "__main__":
    unittest.main()
