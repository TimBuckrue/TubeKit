"""The project TubeKit for Unity writes for a profile with generated code, built offline: the plugin and the self-test
suite "items" (SelfTestItems.cs, SelfTestGuns.cs for rounds, magazines, and guns, and SelfTestHands.cs for hand
shapes) from the package's templates (unity\\com.retubed.tubekit\\Editor\\Profile\\Templates), filled here the same way
the editor fills them (ModSource.cs: lines starting with //# left out, NAMESPACE and CLASS in double braces replaced,
the SHAPED_GRIPS line replaced by the package's shaped grab points, the VENDO_BUTTONS line by the profile's VendO
buttons, nothing else), with TubeKit's own test item package (tests\\items\\mod\\items: a prop, a rail attachment, and
a rail light with a toggle) and two VendO buttons, one Sandbox Only and one shown everywhere. Then `tubekit.py build`, `build
--release`, and `package` on it, with RETUBED's own compiler against TubeKit.dll and the game's assemblies. A second
project has one item of each kind made from a template (tests\\templates\\mod\\items\\own: a round, a magazine, and a
pistol, with a caliber and a magazine fit of the mod's own), and a third TubeKit's hand shapes test package
(tests\\hands\\mod\\items: a shaped prop and a shaped pistol with a state of its own), and a fourth the glove test
package (tests\\gloves\\mod\\items: three glove skins), a fifth the skins test package (tests\\skins\\mod\\items: skins on the
game's items alone), and a sixth its game parts package (tests\\skins\\mod\\items\\parts): their developer and release builds. This is the proof that the generated code compiles before it runs in the game, and that the release holds none
of the test.

    set TUBEKIT_RETUBED=<RETUBED folder>    (see _env.py)
    python tests\\tools\\test_unity_templates.py
"""
import json
import os
import re
import shutil
import sys
import unittest
import zipfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _env  # noqa: E402

import tubekit  # noqa: E402
from tk import dllmeta  # noqa: E402
from tk.common import plain_name  # noqa: E402
from tk.project import Project  # noqa: E402

TEMPLATES = os.path.join(_env.ROOT, "unity", "com.retubed.tubekit", "Editor", "Profile", "Templates")
ITEMS = os.path.join(_env.ROOT, "tests", "items", "mod", "items")
# a round, a magazine, and a pistol made from templates, with definitions of the mod's own
TEMPLATE_ITEMS = os.path.join(_env.ROOT, "tests", "templates", "mod", "items", "own")
# a shaped prop and a shaped pistol on G17Gen3 with a TRIGGER_PRESS change of its own
HAND_ITEMS = os.path.join(_env.ROOT, "tests", "hands", "mod", "items")
# three glove skins on game gloves, with textures drawn in code
GLOVE_ITEMS = os.path.join(_env.ROOT, "tests", "gloves", "mod", "items")
# a package with one level made of Unity's shapes and no item, as TubeKit for Unity exports a scene (levels.json)
LEVEL_ITEMS = os.path.join(_env.ROOT, "tests", "levels", "mod", "package")
# ModSource: the templates and the files they are written to in src
SOURCES = {"Plugin.cs.txt": "Plugin.cs", "SelfTestItems.cs.txt": "SelfTestItems.cs", "SelfTestGuns.cs.txt": "SelfTestGuns.cs",
           "SelfTestHands.cs.txt": "SelfTestHands.cs", "SelfTestLevels.cs.txt": "SelfTestLevels.cs",
           "SelfTestButtons.cs.txt": "SelfTestButtons.cs", "SelfTestGloves.cs.txt": "SelfTestGloves.cs",
           "SelfTestSkins.cs.txt": "SelfTestSkins.cs", "SelfTestGameParts.cs.txt": "SelfTestGameParts.cs",
           "SelfTestHub.cs.txt": "SelfTestHub.cs"}
# items in the Hub and the Facility: a price, an unlock level, and a chip (the hub module's own test package)
HUB_ITEMS = os.path.join(_env.ROOT, "tests", "hub", "mod", "items")
SHAPED_GRIPS = "{{SHAPED_GRIPS}}"
# TubeKit types of the parts new in 1.0.0: a generated plugin names them only for a mod with the part
NEW_PART_TYPES = ("LevelPackage", "ModSounds", "SoundReplacement")
VENDO_BUTTONS = "{{VENDO_BUTTONS}}"
GAME_PARTS = "{{GAME_PARTS}}"
# skins on the game's items (format 8), and a prop and a gun drawing parts of game items, with textures drawn in code
SKIN_ITEMS = os.path.join(_env.ROOT, "tests", "skins", "mod", "items")
PART_ITEMS = os.path.join(_env.ROOT, "tests", "skins", "mod", "items", "parts")
# ModSource.VendoButtons for a profile with two buttons: an item button left Sandbox Only, and a folder button with a
# picture and Sandbox Only off
BUTTONS = [
    'Mod.Vendo.AddButton(new VendoButtonDefinition { Id = "Cube", Name = "CUBE", Color = new UnityEngine.Color(0.84f, 0.46f, 0.15f, 1f), '
    'Order = 0, SandboxOnly = true, Press = VendoButtonAction.OpenItem(ListedItem("TestCube")) });',
    'Mod.Vendo.AddButton(new VendoButtonDefinition { Id = "Shop", Name = "SHOP", Color = new UnityEngine.Color(0.25f, 0.33f, 0.42f, 1f), '
    'PictureFile = Mod.Paths.InPlugin("button_Shop.png"), Order = 1, SandboxOnly = false, '
    'Press = VendoButtonAction.OpenFolder(VendoFolderRef.Parse("game:ToolsAndToys")) });',
]

# ModSource.Reserved: names a mod's namespace may not take (C# keywords, and namespaces the generated code uses)
KEYWORDS = set("""abstract as base bool break byte case catch char checked class const continue decimal default delegate
do double else enum event explicit extern false finally fixed float for foreach goto if implicit in int interface
internal is lock long namespace new null object operator out override params private protected public readonly ref
return sbyte sealed short sizeof stackalloc static string struct switch this throw true try typeof uint ulong unchecked
unsafe ushort using virtual void volatile while""".split())
TAKEN = {"TubeKit", "BepInEx", "UnityEngine", "System", "Footlong", "HarmonyLib", "ModInfo"}


def code_name(assembly):
    """ModSource.CodeName: the namespace made safe from the assembly name"""
    n = re.sub(r"[^A-Za-z0-9_]", "", assembly or "")
    if not n:
        n = "Mod"
    if n[0].isdigit():
        n = "Mod" + n
    if n in KEYWORDS or n in TAKEN:
        n += "Mod"
    return n


def fill(template, namespace, grips=None, buttons=None, parts=(), game_parts=None):
    """ModSource.Fill: a line that starts with //?part is kept without the mark only when parts holds the part, one
    that starts with //!part only when it does not"""
    with open(os.path.join(TEMPLATES, template), encoding="utf-8-sig") as f:
        lines = f.read().replace("\r\n", "\n").split("\n")
    kept = []
    for ln in lines:
        if ln.startswith("//#"):
            continue
        if ln.startswith(("//?", "//!")):
            end = ln.find(" ")
            part = ln[3:] if end < 0 else ln[3:end]
            if (part in parts) != (ln[2] == "?"):
                continue
            ln = "" if end < 0 else ln[end + 1:]
        if SHAPED_GRIPS in ln:
            entries, none = grips, "// none: the package has no hand shapes"
        elif VENDO_BUTTONS in ln:
            entries, none = buttons, "// none: the profile has no VendO buttons"
        elif GAME_PARTS in ln:
            entries, none = game_parts, "// none: the package has no game parts"
        else:
            kept.append(ln)
            continue
        indent = ln[:len(ln) - len(ln.lstrip())]
        kept += [indent + g for g in entries] if entries else [indent + none]
    return "\n".join(kept).replace("{{NAMESPACE}}", namespace).replace("{{CLASS}}", namespace + "Plugin")


def cs_string(s):
    """ModSource.CsString"""
    out = []
    for c in s or "":
        if c in '\\"':
            out.append("\\" + c)
        elif ord(c) < 0x20 or ord(c) > 0x7E:
            out.append("\\u%04x" % ord(c))
        else:
            out.append(c)
    return '"' + "".join(out) + '"'


def shaped_grips(items_json):
    """ModSource.ShapedGrips: per item and grab point, the right hand then the left when a shape changes it, each with
    the states it has changes of its own in"""
    with open(items_json, encoding="utf-8") as f:
        doc = json.load(f)
    lines = []
    for it in doc.get("items", []):
        shapes = it.get("handShapes") or []
        points = []
        for s in shapes:
            if s["grabPoint"] not in points:
                points.append(s["grabPoint"])
        for point in points:
            for hand, side in (("right", "Right"), ("left", "Left")):
                mine = [s for s in shapes if s["grabPoint"] == point and s.get(hand) is not None]
                if not mine:
                    continue
                states = []
                for s in mine:
                    st = s.get("shape") or "main"
                    if st != "main" and st not in states:
                        states.append(st)
                args = [cs_string(it["id"]), cs_string(point), "HandSide." + side] + [cs_string(st) for st in states]
                lines.append("new ShapedGrip(" + ", ".join(args) + "),")
    return lines


def game_part_lines(items_json):
    """ModSource.GamePartLines: one C# array per node with a game part: the item, the node, the game item, and the part"""
    with open(items_json, encoding="utf-8") as f:
        doc = json.load(f)
    lines = []
    for it in doc.get("items", []):
        for n in it.get("nodes") or []:
            g = n.get("gamePart")
            if g:
                lines.append("new[] { " + ", ".join(cs_string(x) for x in (it["id"], n["name"], g["item"], g.get("part") or "")) + " },")
    return lines


def parts_of(folder, grips, buttons=None):
    """ModSource.PartsOf for a profile with generated code and no sound replacements: levels, a template kind in the
    package, shaped grips, and VendO buttons"""
    with open(os.path.join(folder, "items", "items.json"), encoding="utf-8") as f:
        doc = json.load(f)
    parts = set()
    if os.path.isfile(os.path.join(folder, "items", "levels.json")):
        parts.add("levels")
    if any(it.get("kind") in ("round", "magazine", "firearm_from_template") for it in doc.get("items", [])):
        parts.add("guns")
    if any(it.get("kind") == "gloves" for it in doc.get("items", [])):
        parts.add("gloves")
    if doc.get("skins"):
        parts.add("skins")
    if game_part_lines(os.path.join(folder, "items", "items.json")):
        parts.add("gameparts")
    if grips:
        parts.add("hands")
    if buttons:
        parts.add("buttons")
    if any(it.get("hub") is not None for it in doc.get("items", [])):
        parts.add("hub")
    return parts


# the part each file of the suite is written for (ModBuild: only for a mod with the part)
PART_FILES = {"SelfTestGuns.cs.txt": "guns", "SelfTestHands.cs.txt": "hands", "SelfTestLevels.cs.txt": "levels",
              "SelfTestButtons.cs.txt": "buttons", "SelfTestGloves.cs.txt": "gloves", "SelfTestSkins.cs.txt": "skins",
              "SelfTestGameParts.cs.txt": "gameparts", "SelfTestHub.cs.txt": "hub"}


def sources_for(parts):
    return sorted(target for template, target in SOURCES.items() if PART_FILES.get(template, None) in (None, *parts))


def write_project(folder, name, retubed, assembly=None, items=ITEMS, tubekit="1.0.0", buttons=None):
    """what ModBuild.Prepare writes for a profile with generated code, items exported into items"""
    asm = assembly or plain_name(name)
    ns = code_name(asm)
    os.makedirs(os.path.join(folder, "src"))
    shutil.copytree(items, os.path.join(folder, "items"), ignore=shutil.ignore_patterns("own", "parts", "mistakes"))
    grips = shaped_grips(os.path.join(folder, "items", "items.json"))
    parts = parts_of(folder, grips, buttons)
    for template, target in SOURCES.items():
        if template in PART_FILES and PART_FILES[template] not in parts:
            continue
        with open(os.path.join(folder, "src", target), "w", encoding="utf-8", newline="\n") as f:
            f.write(fill(template, ns, grips, buttons, parts, game_part_lines(os.path.join(folder, "items", "items.json"))))
    with open(os.path.join(folder, "README.md"), "w", encoding="utf-8", newline="\n") as f:
        f.write(f"# {name}\n\nRail parts for testing.\n")
    data = {"guid": "tester." + asm.lower(), "name": name, "version": "1.2.3", "author": "tester",
            "description": "Rail parts for testing.", "retubed": retubed, "tubekit": tubekit, "assembly": asm,
            "package": {"name": re.sub(r"[^A-Za-z0-9_]", "_", name), "files": ["README.md"]}, "bundles": [],
            "items": "items", "website": ""}
    with open(os.path.join(folder, "tubekit.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(data, f, indent=2)
    return ns


class FillTest(unittest.TestCase):
    def test_templates_have_only_their_placeholders(self):
        for t in SOURCES:
            with open(os.path.join(TEMPLATES, t), encoding="utf-8") as f:
                text = f.read()
            want = ["CLASS", "NAMESPACE"] + (["SHAPED_GRIPS"] if t == "SelfTestHands.cs.txt" else []) \
                + (["VENDO_BUTTONS"] if t == "Plugin.cs.txt" else []) + (["GAME_PARTS"] if t == "SelfTestGameParts.cs.txt" else [])
            self.assertEqual(sorted(set(re.findall(r"\{\{([A-Z_]+)\}\}", text))), sorted(want), t)
            for grips, buttons, parts in ((None, None, ()), (['new ShapedGrip("A", "B", HandSide.Right),'], BUTTONS,
                                                             ("levels", "sounds", "guns", "hands", "buttons", "gloves", "skins", "gameparts", "hub"))):
                filled = fill(t, "RailKit", grips, buttons, parts)
                self.assertNotIn("{{", filled)
                self.assertNotIn("//#", filled)
                self.assertFalse(re.search(r"^//[?!]", filled, re.M), t)
                self.assertIn("namespace RailKit", filled)
                self.assertIn("RailKitPlugin", filled)

    def test_shaped_grips_line_by_line(self):
        """the SHAPED_GRIPS line: one entry per line at its indent, a comment when there is none"""
        text = fill("SelfTestHands.cs.txt", "RailKit", ["new ShapedGrip(\"A\", \"B\", HandSide.Right),", "new ShapedGrip(\"A\", \"B\", HandSide.Left),"])
        lines = [ln for ln in text.split("\n") if "new ShapedGrip(\"A\"" in ln]
        self.assertEqual(len(lines), 2)
        self.assertTrue(all(ln.startswith("                new ShapedGrip(") for ln in lines), lines)
        self.assertIn("                // none: the package has no hand shapes", fill("SelfTestHands.cs.txt", "RailKit"))

    def test_vendo_buttons_line_by_line(self):
        """the VENDO_BUTTONS line: one statement per line at its indent in AddButtons, a comment when there is none"""
        text = fill("Plugin.cs.txt", "RailKit", buttons=BUTTONS)
        lines = [ln for ln in text.split("\n") if "Mod.Vendo.AddButton(" in ln]
        self.assertEqual([ln.strip() for ln in lines], BUTTONS)
        self.assertTrue(all(ln.startswith("            Mod.Vendo.AddButton(") for ln in lines), lines)
        empty = fill("Plugin.cs.txt", "RailKit")
        self.assertIn("            // none: the profile has no VendO buttons", empty)
        self.assertNotIn("Mod.Vendo.AddButton(", empty)
        self.assertIn("AddButtons();", empty)

    def test_shaped_grips_of_the_hands_package(self):
        """each shaped grab point with each hand it changes, and the states that hand has changes of its own in"""
        self.assertEqual(shaped_grips(os.path.join(HAND_ITEMS, "items.json")), [
            'new ShapedGrip("TestShapedGrip", "Grip", HandSide.Right),',
            'new ShapedGrip("TestShapedGrip", "Grip", HandSide.Left),',
            'new ShapedGrip("TestShapedPistol", "_MainGrip", HandSide.Right, "TRIGGER_PRESS"),',
            'new ShapedGrip("TestShapedPistol", "_MainGrip", HandSide.Left),',
        ])
        self.assertEqual(shaped_grips(os.path.join(ITEMS, "items.json")), [])
        self.assertEqual(cs_string('a"b\\cé'), '"a\\"b\\\\c\\u00e9"')

    def test_hands_use_only_tubekit(self):
        """the hands' test calls TubeKit's API and the player's head only: no reading of items.json, no game hand types"""
        text = fill("SelfTestHands.cs.txt", "RailKit")
        for word in ("JsonUtility", "items.json", "System.IO", "HandPoseAsset", "alternatePoses", "mainPose"):
            self.assertNotIn(word, text)
        for call in ("ItemFeatures.Hands", "run.Hands.Show", "run.Hands.Picture", "run.Hands.Blend", "run.Hands.Clear",
                     "run.Arms.Steady", "HandSide.Right", "HandSide.Left"):
            self.assertIn(call, text)

    def test_guns_use_only_tubekit(self):
        """the fired test calls TubeKit's API only: no game types, no reading of items.json"""
        text = fill("SelfTestGuns.cs.txt", "RailKit")
        for word in ("Footlong", "JsonUtility", "items.json", "System.IO"):
            self.assertNotIn(word, text)
        for call in ("Arms.MagazineFor", "Arms.RoundFor", "Arms.GunFor", "Arms.HasMode", "Arms.Capacity", "Arms.BaseVelocity",
                     "item.Round", "item.Magazine", "gun.Firearm"):
            self.assertIn(call, text)

    def test_gloves_wear_and_check_both_hands(self):
        """the gloves' test wears each glove in the right glove slot, checks the skin on both drawn hands, pictures them,
        and reads no items.json. The items' suite calls it only for a mod with a glove"""
        text = fill("SelfTestGloves.cs.txt", "RailKit", parts=("gloves",))
        for word in ("JsonUtility", "items.json", "System.IO"):
            self.assertNotIn(word, text)
        for call in ("ItemFeatures.Gloves", "wearableSlots.gloveRight", "WearingGloves", "_BaseMap", "run.Picture("):
            self.assertIn(call, text)
        self.assertIn("GlovesEverything(items)", fill("SelfTestItems.cs.txt", "RailKit", parts=("gloves",)))
        self.assertNotIn("GlovesEverything", fill("SelfTestItems.cs.txt", "RailKit", parts=("guns", "hands")))

    def test_levels_use_only_tubekit(self):
        """the levels' test calls TubeKit's API, and names the game only for the player and the VendO: no reading of levels.json"""
        text = fill("SelfTestLevels.cs.txt", "RailKit")
        for word in ("JsonUtility", "levels.json", "System.IO", "RenderSettings"):
            self.assertNotIn(word, text)
        for call in ("owner.Levels", "run.LoadLevel(level.ContentId", "level.IsBuilt", "level.Unloaded", "run.ReturnToHub()", "run.Picture("):
            self.assertIn(call, text)
        plugin = fill("Plugin.cs.txt", "RailKit", parts=("levels",))
        self.assertIn("Levels = Mod.Levels.AddPackage(Package);", plugin)
        self.assertIn("items/levels.json", plugin)

    def test_parts_named_only_when_the_mod_has_them(self):
        """a mod without levels or sound replacements: its plugin and test name no type or call of those parts, which
        an older TubeKit lacks (the profile's checks ask for the newer TubeKit only when the mod has the part)"""
        for t in ("Plugin.cs.txt", "SelfTestItems.cs.txt"):
            plain = fill(t, "RailKit", parts=("guns", "hands"))
            for word in ("LevelPackage", "Mod.Levels", "owner.Levels", "LevelsEverything", "LevelsSeconds", "levels.json",
                         "Mod.Sounds", "TubeFeatures.Sounds"):
                self.assertNotIn(word, plain, t)
        self.assertIn('": no items."', fill("Plugin.cs.txt", "RailKit"))
        self.assertIn("Mod.Sounds.All.Count", fill("Plugin.cs.txt", "RailKit", parts=("sounds",)))
        self.assertIn("owner.Mod.Sounds.All", fill("SelfTestItems.cs.txt", "RailKit", parts=("sounds",)))
        items = fill("SelfTestItems.cs.txt", "RailKit")
        for word in ("KindsWork", "FireEverything", "HandsEverything", "HandsSeconds"):
            self.assertNotIn(word, items)
        everything = fill("SelfTestItems.cs.txt", "RailKit", parts=("guns", "hands", "levels"))
        for word in ("KindsWork(items)", "FireEverything(items)", "HandsEverything(items)", "ItemsSuite.HandsSeconds",
                     "LevelsEverything()", "ItemsSuite.LevelsSeconds(this)"):
            self.assertIn(word, everything)

    def test_buttons_tested_only_with_buttons(self):
        """the profile's VendO buttons: the generated test looks for them in the Hub and presses them in the Indoor Range,
        with the runner's own calls, and names none of that for a mod without buttons"""
        text = fill("SelfTestButtons.cs.txt", "RailKit", parts=("buttons",))
        for call in ("owner.Mod.Vendo.Buttons", "run.VendoButtonShown(b)", "run.PressVendoButton(b)", "run.VendoCurrentApp()",
                     "b.Definition.SandboxOnly", "run.WaitForHub()"):
            self.assertIn(call, text)
        for word in ("Footlong", "JsonUtility", "System.IO"):
            self.assertNotIn(word, text)
        items = fill("SelfTestItems.cs.txt", "RailKit", parts=("buttons",))
        for word in ("ButtonsInHub()", "ButtonsInRange()", "ItemsSuite.ButtonsSeconds"):
            self.assertIn(word, items)
        plain = fill("SelfTestItems.cs.txt", "RailKit")
        for word in ("ButtonsIn", "ButtonsSeconds", "Vendo.Buttons"):
            self.assertNotIn(word, plain)

    def test_hub_tested_only_with_hub(self):
        """items in the Hub and the Facility: the generated test reads the game's level rewards and each item's price, in
        the Hub, and names none of that for a mod without a Hub part"""
        text = fill("SelfTestHub.cs.txt", "RailKit", parts=("hub",))
        for call in ("owner.Mod.Vendo.Items", "v.Definition.Hub", "levelUpRewards", "GetTotalItemsForLevel", "ItemVendableDef",
                     "run.WaitForHub()"):
            self.assertIn(call, text)
        for word in ("JsonUtility", "items.json", "System.IO"):
            self.assertNotIn(word, text)
        items = fill("SelfTestItems.cs.txt", "RailKit", parts=("hub",))
        for word in ("HubParts()", "ItemsSuite.HubSeconds"):
            self.assertIn(word, items)
        plain = fill("SelfTestItems.cs.txt", "RailKit", parts=("guns", "buttons"))
        for word in ("HubParts", "HubSeconds"):
            self.assertNotIn(word, plain)

    def test_skins_tested_only_with_skins(self):
        """the skins' test spawns each game item a skin names and checks its materials draw the skin's copies, with
        TubeKit's API and no reading of items.json. The items' suite calls it only for a mod with a skin, and alone for a
        mod of skins alone"""
        text = fill("SelfTestSkins.cs.txt", "RailKit", parts=("skins",))
        for word in ("JsonUtility", "items.json", "System.IO"):
            self.assertNotIn(word, text)
        for call in ("ItemFeatures.Skins", "owner.Package.Skins", "s.LeftOut", "skin.Materials", "run.Spawn(item", "Picture(item"):
            self.assertIn(call, text)
        items = fill("SelfTestItems.cs.txt", "RailKit", parts=("skins",))
        for word in ("SkinsEverything()", "SkinsAlone()", "ItemsSuite.SkinsSeconds(this)"):
            self.assertIn(word, items)
        plain = fill("SelfTestItems.cs.txt", "RailKit", parts=("guns", "gloves"))
        for word in ("SkinsEverything", "SkinsAlone", "SkinsSeconds", "GamePartsOf"):
            self.assertNotIn(word, plain)

    def test_game_parts_line_by_line(self):
        """the GAME_PARTS line: one array per node with a game part at its indent, a comment when there is none"""
        lines = game_part_lines(os.path.join(PART_ITEMS, "items.json"))
        self.assertTrue(lines and all(ln.startswith("new[] { ") and ln.endswith(" },") for ln in lines), lines)
        text = fill("SelfTestGameParts.cs.txt", "RailKit", parts=("gameparts",), game_parts=lines)
        got = [ln.strip() for ln in text.split("\n") if ln.strip().startswith("new[] { ")]
        self.assertEqual(got, lines)
        self.assertIn("                // none: the package has no game parts", fill("SelfTestGameParts.cs.txt", "RailKit"))
        self.assertIn("GamePartsOf(id, go, built)", fill("SelfTestItems.cs.txt", "RailKit", parts=("gameparts",)))
        self.assertEqual(game_part_lines(os.path.join(ITEMS, "items.json")), [])

    def test_code_names(self):
        self.assertEqual(code_name("RailKit"), "RailKit")
        self.assertEqual(code_name("Rail.Kit-2"), "RailKit2")
        self.assertEqual(code_name("2Fast"), "Mod2Fast")
        self.assertEqual(code_name("event"), "eventMod")
        self.assertEqual(code_name("TubeKit"), "TubeKitMod")
        self.assertEqual(code_name(""), "Mod")


@unittest.skipUnless(_env.READY, _env.WHY)
class GeneratedProjectTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.tmp, cls.cleanup = _env.temp("tk_unity_gen_")
        cls.r = _env.retubed()
        cls.tk = _env.tubekit_dll()
        os.environ["TUBEKIT_DLL"] = cls.tk
        _env.use_recomp()
        cls.folder = os.path.join(cls.tmp, "TubeKitBuild", "RailKit")
        write_project(cls.folder, "Rail Kit", cls.r.root, buttons=BUTTONS)
        cls.p = Project.load(cls.folder)

    @classmethod
    def tearDownClass(cls):
        cls.cleanup()

    def tool(self, *args, folder=None):
        """tubekit.py as ModBuild.Run runs it: in the build folder"""
        import contextlib
        import io
        old = os.getcwd()
        out = io.StringIO()
        os.chdir(folder or self.folder)
        try:
            with contextlib.redirect_stdout(out):
                code = tubekit.main(list(args))
        finally:
            os.chdir(old)
        return code, out.getvalue()

    def test_1_developer_build(self):
        self.assertEqual(self.p.problems(), [])
        self.assertEqual(self.p.suites(), ["items"])
        code, text = self.tool("build")
        self.assertEqual(code, 0, text)
        self.assertIn("(0 errors, 0 warnings", text)
        info = dllmeta.read(self.p.dll(), self.r)
        self.assertEqual(info["configuration"], "Development")
        pl = info["plugins"][0]
        self.assertEqual((pl["guid"], pl["name"], pl["version"]), ("tester.railkit", "Rail Kit", "1.2.3"))
        self.assertIn(["retubed.tubekit", "1.0.0"], pl["deps"])
        self.assertIn(("RailKit", "RailKitPlugin"), info["types"])
        self.assertEqual(sorted(os.listdir(os.path.join(self.folder, "src"))), sources_for(("buttons",)))
        # a mod without levels or sounds names none of their types: it loads on a TubeKit without them
        self.assertFalse([t for t in info["typerefs"] if t[1] in NEW_PART_TYPES], info["typerefs"])

    def test_2_release_build(self):
        code, text = self.tool("build", "--release")
        self.assertEqual(code, 0, text)
        self.assertIn("(0 errors, 0 warnings", text)
        info = dllmeta.read(self.p.dll(release=True), self.r)
        self.assertEqual(info["configuration"], "Release")
        self.assertFalse([t for t in info["types"] if "SelfTest" in t[1] or "ItemsSuite" in t[1]], info["types"])
        self.assertFalse([t for t in info["typerefs"] if t[1].startswith("SelfTest")], info["typerefs"])
        self.assertFalse([n for n, _ in info["references"] if n.startswith("Footlong")], info["references"])
        self.assertFalse([t for t in info["typerefs"] if t[1] in NEW_PART_TYPES], info["typerefs"])

    def test_3_package(self):
        code, text = self.tool("package", "--out", os.path.join(self.folder, "dist"))
        self.assertEqual(code, 0, text)
        path = os.path.join(self.folder, "dist", "tester-Rail_Kit-1.2.3.zip")
        self.assertTrue(os.path.isfile(path), text)
        self.assertIn(path + ":", text)       # ModBuild reads the zip's path from this line
        with zipfile.ZipFile(path) as z:
            names = z.namelist()
        self.assertEqual(names[:2], ["manifest.json", "RailKit.dll"])
        for n in ("items/items.json", "items/meshes.bin", "items/icons/TestRailBlock.png", "README.md"):
            self.assertIn(n, names)
        if self.r.modman():
            self.assertIn("listed as Rail Kit 1.2.3 by tester", text)

    def test_4_safe_names_compile(self):
        folder = os.path.join(self.tmp, "TubeKitBuild", "event")
        ns = write_project(folder, "event", self.r.root)
        self.assertEqual(ns, "eventMod")
        code, text = self.tool("build", folder=folder)
        self.assertEqual(code, 0, text)
        self.assertIn("(0 errors, 0 warnings", text)


@unittest.skipUnless(_env.READY, _env.WHY)
class GeneratedTemplateKindsTest(unittest.TestCase):
    """a profile with a round, a magazine, and a gun made from templates: the generated test fires them"""
    TEST_TYPES = ("ItemsSuite", "Rig")

    @classmethod
    def setUpClass(cls):
        cls.tmp, cls.cleanup = _env.temp("tk_unity_gen_arms_")
        cls.r = _env.retubed()
        os.environ["TUBEKIT_DLL"] = _env.tubekit_dll()
        _env.use_recomp()
        cls.folder = os.path.join(cls.tmp, "TubeKitBuild", "OwnCartridge")
        write_project(cls.folder, "Own Cartridge", cls.r.root, items=TEMPLATE_ITEMS, tubekit="1.0.0")
        cls.p = Project.load(cls.folder)

    @classmethod
    def tearDownClass(cls):
        cls.cleanup()

    tool = GeneratedProjectTest.tool

    def test_0_one_of_each_kind(self):
        with open(os.path.join(self.folder, "items", "items.json"), encoding="utf-8") as f:
            doc = json.load(f)
        self.assertEqual(sorted(i["kind"] for i in doc["items"]), ["firearm_from_template", "magazine", "round"])
        self.assertTrue(doc.get("definitions"))
        self.assertEqual(sorted(os.listdir(os.path.join(self.folder, "src"))), sources_for(("guns",)))

    def test_1_developer_build(self):
        self.assertEqual(self.p.problems(), [])
        self.assertEqual(self.p.suites(), ["items"])
        code, text = self.tool("build")
        self.assertEqual(code, 0, text)
        self.assertIn("(0 errors, 0 warnings", text)
        info = dllmeta.read(self.p.dll(), self.r)
        self.assertEqual(info["configuration"], "Development")
        names = {t[1].split("/")[-1] for t in info["types"]}       # a nested type is Outer/Inner
        for t in self.TEST_TYPES:
            self.assertIn(t, names, info["types"])
        self.assertTrue([t for t in info["typerefs"] if t[1] in ("SelfTestArms", "ShotReport", "PackageRound")], info["typerefs"])
        # the guns' test reads no item definitions of the game (the rail checks name a mount type, as before)
        defs = ("ItemDef", "ItemDb", "ItemFirearmDef", "ItemRoundContainerDef", "ItemRoundDef", "JsonUtility")
        self.assertFalse([t for t in info["typerefs"] if t[1] in defs], info["typerefs"])

    def test_2_release_build_holds_no_test(self):
        code, text = self.tool("build", "--release")
        self.assertEqual(code, 0, text)
        self.assertIn("(0 errors, 0 warnings", text)
        info = dllmeta.read(self.p.dll(release=True), self.r)
        self.assertEqual(info["configuration"], "Release")
        self.assertEqual([t for t in info["types"] if t[1].split("/")[-1] in self.TEST_TYPES or "SelfTest" in t[1]], [], info["types"])
        self.assertEqual([t for t in info["typerefs"] if t[1].startswith("SelfTest") or t[1] in ("ShotReport", "JsonUtility")], [],
                         info["typerefs"])
        self.assertEqual([n for n, _ in info["references"] if n.startswith("Footlong")], [], info["references"])


@unittest.skipUnless(_env.READY, _env.WHY)
class GeneratedHandShapesTest(unittest.TestCase):
    """a profile with a shaped prop and a shaped pistol: the generated test shows and pictures each shaped grip"""
    TEST_TYPES = ("ItemsSuite", "Rig", "ShapedGrip")

    @classmethod
    def setUpClass(cls):
        cls.tmp, cls.cleanup = _env.temp("tk_unity_gen_hands_")
        cls.r = _env.retubed()
        os.environ["TUBEKIT_DLL"] = _env.tubekit_dll()
        _env.use_recomp()
        cls.folder = os.path.join(cls.tmp, "TubeKitBuild", "ShapedGrips")
        write_project(cls.folder, "Shaped Grips", cls.r.root, items=HAND_ITEMS, tubekit="1.0.0")
        cls.p = Project.load(cls.folder)

    @classmethod
    def tearDownClass(cls):
        cls.cleanup()

    tool = GeneratedProjectTest.tool

    def test_0_the_grips_are_listed(self):
        with open(os.path.join(self.folder, "src", "SelfTestHands.cs"), encoding="utf-8") as f:
            text = f.read()
        self.assertIn('new ShapedGrip("TestShapedPistol", "_MainGrip", HandSide.Right, "TRIGGER_PRESS"),', text)
        self.assertEqual(text.count("new ShapedGrip(\""), 4)
        self.assertEqual(sorted(os.listdir(os.path.join(self.folder, "src"))), sources_for(("guns", "hands")))

    def test_1_developer_build(self):
        self.assertEqual(self.p.problems(), [])
        self.assertEqual(self.p.suites(), ["items"])
        code, text = self.tool("build")
        self.assertEqual(code, 0, text)
        self.assertIn("(0 errors, 0 warnings", text)
        info = dllmeta.read(self.p.dll(), self.r)
        self.assertEqual(info["configuration"], "Development")
        names = {t[1].split("/")[-1] for t in info["types"]}
        for t in self.TEST_TYPES:
            self.assertIn(t, names, info["types"])
        self.assertTrue([t for t in info["typerefs"] if t[1] == "SelfTestHands"], info["typerefs"])

    def test_2_release_build_holds_no_test(self):
        code, text = self.tool("build", "--release")
        self.assertEqual(code, 0, text)
        self.assertIn("(0 errors, 0 warnings", text)
        info = dllmeta.read(self.p.dll(release=True), self.r)
        self.assertEqual(info["configuration"], "Release")
        self.assertEqual([t for t in info["types"] if t[1].split("/")[-1] in self.TEST_TYPES or "SelfTest" in t[1]], [], info["types"])
        self.assertEqual([t for t in info["typerefs"] if t[1].startswith("SelfTest") or t[1] in ("HandSide", "ItemFeatures")], [],
                         info["typerefs"])
        self.assertEqual([n for n, _ in info["references"] if n.startswith("Footlong")], [], info["references"])


@unittest.skipUnless(_env.READY, _env.WHY)
class GeneratedGlovesTest(unittest.TestCase):
    """a profile with three glove skins: the generated test wears each and checks both hands"""
    TEST_TYPES = ("ItemsSuite",)
    # a TubeKit type the generated test of the part names
    FEATURES = "ItemFeatures"

    @classmethod
    def setUpClass(cls):
        cls.tmp, cls.cleanup = _env.temp("tk_unity_gen_gloves_")
        cls.r = _env.retubed()
        os.environ["TUBEKIT_DLL"] = _env.tubekit_dll()
        _env.use_recomp()
        cls.folder = os.path.join(cls.tmp, "TubeKitBuild", "GridGloves")
        write_project(cls.folder, "Grid Gloves", cls.r.root, items=GLOVE_ITEMS, tubekit="1.1.0")
        cls.p = Project.load(cls.folder)

    @classmethod
    def tearDownClass(cls):
        cls.cleanup()

    tool = GeneratedProjectTest.tool

    def test_0_gloves_only(self):
        with open(os.path.join(self.folder, "items", "items.json"), encoding="utf-8") as f:
            doc = json.load(f)
        self.assertEqual(sorted(i["kind"] for i in doc["items"]), ["gloves", "gloves", "gloves"])
        self.assertEqual(sorted(os.listdir(os.path.join(self.folder, "src"))), sources_for(("gloves",)))

    def test_1_developer_build(self):
        self.assertEqual(self.p.problems(), [])
        self.assertEqual(self.p.suites(), ["items"])
        code, text = self.tool("build")
        self.assertEqual(code, 0, text)
        self.assertIn("(0 errors, 0 warnings", text)
        info = dllmeta.read(self.p.dll(), self.r)
        self.assertEqual(info["configuration"], "Development")
        names = {t[1].split("/")[-1] for t in info["types"]}
        for t in self.TEST_TYPES:
            self.assertIn(t, names, info["types"])
        self.assertTrue([t for t in info["typerefs"] if t[1] == self.FEATURES], info["typerefs"])

    def test_2_release_build_holds_no_test(self):
        code, text = self.tool("build", "--release")
        self.assertEqual(code, 0, text)
        self.assertIn("(0 errors, 0 warnings", text)
        info = dllmeta.read(self.p.dll(release=True), self.r)
        self.assertEqual(info["configuration"], "Release")
        self.assertEqual([t for t in info["types"] if t[1].split("/")[-1] in self.TEST_TYPES or "SelfTest" in t[1]], [], info["types"])
        self.assertEqual([n for n, _ in info["references"] if n.startswith("Footlong")], [], info["references"])


@unittest.skipUnless(_env.READY, _env.WHY)
class GeneratedHubTest(GeneratedGlovesTest):
    """a profile whose items are sold in the Hub and the Facility: the generated test checks their unlock and price"""
    FEATURES = "VendoItemDefinition"

    @classmethod
    def setUpClass(cls):
        cls.tmp, cls.cleanup = _env.temp("tk_unity_gen_hub_")
        cls.r = _env.retubed()
        os.environ["TUBEKIT_DLL"] = _env.tubekit_dll()
        _env.use_recomp()
        cls.folder = os.path.join(cls.tmp, "TubeKitBuild", "HubKit")
        write_project(cls.folder, "Hub Kit", cls.r.root, items=HUB_ITEMS, tubekit="1.0.0")
        cls.p = Project.load(cls.folder)

    def test_0_gloves_only(self):
        """items with a Hub part: the Hub's part of the suite beside the guns'"""
        src = sorted(os.listdir(os.path.join(self.folder, "src")))
        self.assertIn("SelfTestHub.cs", src)
        self.assertEqual(src, sources_for(parts_of(self.folder, shaped_grips(os.path.join(self.folder, "items", "items.json")))))


@unittest.skipUnless(_env.READY, _env.WHY)
class GeneratedSkinsTest(GeneratedGlovesTest):
    """a profile of skins on the game's items alone: the generated test spawns each item a skin names"""

    @classmethod
    def setUpClass(cls):
        cls.tmp, cls.cleanup = _env.temp("tk_unity_gen_skins_")
        cls.r = _env.retubed()
        os.environ["TUBEKIT_DLL"] = _env.tubekit_dll()
        _env.use_recomp()
        cls.folder = os.path.join(cls.tmp, "TubeKitBuild", "GridSkins")
        write_project(cls.folder, "Grid Skins", cls.r.root, items=SKIN_ITEMS, tubekit="1.2.0")
        cls.p = Project.load(cls.folder)

    def test_0_gloves_only(self):
        """skins alone: no item, and the skins' part of the suite"""
        with open(os.path.join(self.folder, "items", "items.json"), encoding="utf-8") as f:
            doc = json.load(f)
        self.assertEqual(doc["items"], [])
        self.assertTrue(doc["skins"])
        self.assertEqual(sorted(os.listdir(os.path.join(self.folder, "src"))), sources_for(("skins",)))


@unittest.skipUnless(_env.READY, _env.WHY)
class GeneratedGamePartsTest(GeneratedGlovesTest):
    """a profile whose items draw parts of game items: the generated test checks each node's part"""
    FEATURES = "BuiltItem"

    @classmethod
    def setUpClass(cls):
        cls.tmp, cls.cleanup = _env.temp("tk_unity_gen_parts_")
        cls.r = _env.retubed()
        os.environ["TUBEKIT_DLL"] = _env.tubekit_dll()
        _env.use_recomp()
        cls.folder = os.path.join(cls.tmp, "TubeKitBuild", "PartProps")
        write_project(cls.folder, "Part Props", cls.r.root, items=PART_ITEMS, tubekit="1.2.0")
        cls.p = Project.load(cls.folder)

    def test_0_gloves_only(self):
        """game parts: the part of the suite with one array per node"""
        src = sorted(os.listdir(os.path.join(self.folder, "src")))
        self.assertIn("SelfTestGameParts.cs", src)
        with open(os.path.join(self.folder, "src", "SelfTestGameParts.cs"), encoding="utf-8") as f:
            text = f.read()
        self.assertNotIn("// none: the package has no game parts", text)


@unittest.skipUnless(_env.READY, _env.WHY)
class GeneratedLevelsTest(unittest.TestCase):
    """a profile with one level made in the editor and no item: the generated plugin adds it, and its test loads it"""

    @classmethod
    def setUpClass(cls):
        cls.tmp, cls.cleanup = _env.temp("tk_unity_gen_levels_")
        cls.r = _env.retubed()
        os.environ["TUBEKIT_DLL"] = _env.tubekit_dll()
        _env.use_recomp()
        cls.folder = os.path.join(cls.tmp, "TubeKitBuild", "ShapeYard")
        write_project(cls.folder, "Shape Yard", cls.r.root, items=LEVEL_ITEMS, tubekit="1.0.0")
        cls.p = Project.load(cls.folder)

    @classmethod
    def tearDownClass(cls):
        cls.cleanup()

    tool = GeneratedProjectTest.tool

    def test_0_a_level_and_no_item(self):
        with open(os.path.join(self.folder, "items", "items.json"), encoding="utf-8") as f:
            self.assertEqual(json.load(f)["items"], [])
        self.assertTrue(os.path.isfile(os.path.join(self.folder, "items", "levels.json")))
        self.assertEqual(sorted(os.listdir(os.path.join(self.folder, "src"))), sources_for(("levels",)))

    def test_1_developer_build(self):
        self.assertEqual(self.p.problems(), [])
        self.assertEqual(self.p.suites(), ["items"])
        code, text = self.tool("build")
        self.assertEqual(code, 0, text)
        self.assertIn("(0 errors, 0 warnings", text)
        info = dllmeta.read(self.p.dll(), self.r)
        self.assertTrue([t for t in info["typerefs"] if t[1] == "LevelPackage"], info["typerefs"])

    def test_2_release_build_holds_no_test(self):
        code, text = self.tool("build", "--release")
        self.assertEqual(code, 0, text)
        self.assertIn("(0 errors, 0 warnings", text)
        info = dllmeta.read(self.p.dll(release=True), self.r)
        self.assertEqual([t for t in info["types"] if "SelfTest" in t[1] or t[1].split("/")[-1] == "ItemsSuite"], [], info["types"])
        self.assertTrue([t for t in info["typerefs"] if t[1] == "LevelPackage"], info["typerefs"])
        self.assertEqual([n for n, _ in info["references"] if n.startswith("Footlong")], [], info["references"])

    def test_3_package_ships_the_level(self):
        code, text = self.tool("package", "--out", os.path.join(self.folder, "dist"))
        self.assertEqual(code, 0, text)
        with zipfile.ZipFile(os.path.join(self.folder, "dist", "tester-Shape_Yard-1.2.3.zip")) as z:
            names = z.namelist()
        for n in ("items/items.json", "items/levels.json", "items/levels/ShapeYard.png"):
            self.assertIn(n, names)


if __name__ == "__main__":
    unittest.main()
