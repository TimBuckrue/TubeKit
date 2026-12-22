"""Offline checks of built items in the player's storage (src\\Items\\Backend\\ItemStorage.cs). Nothing here runs the game.

    python tests\\items\\test_storage.py

The rule they hold: no save of the game's ever names a mod's content ID. A built item can sit in a pocket, a quick belt
slot, or a storage grid, and the game saves those through objects with an enabled SerializableObjectRoot only, so:
- no file of the built family (src\\Items outside Templates and Saves) adds or points a SerializableObjectRoot. Saving
  stage 3 adds one in one place only, BuiltRoots.Give, switched off at once, as a template copy's is. The saving code
  switches on only a template item's own, TubeKit's chip's, or a built item's that names its definition, for the full
  pass;
- the stand-in storage definition is never registered with the game's content (no ID, no item database rebuild);
- the spawn lock, which copies an item through a save, is kept off a built item on its own: by the prefix, else by the
  stand-in's allowSpawnLock;
- a Storable is only added with a definition, which the game reads without a check on a compound body's children.
The in-game proof is the items suite's storage stage (tests\\items\\mod\\SelfTestStorage.cs), which build_mod.py compiles.
"""
import glob
import os
import re
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
ITEMS = os.path.join(ROOT, "src", "Items")
STORAGE = os.path.join(ITEMS, "Backend", "ItemStorage.cs")


def read(path):
    with open(path, encoding="utf-8") as f:
        return f.read()


def code(text):
    """the C# text without its comments and string literals"""
    text = re.sub(r"//[^\n]*", "", text)
    text = re.sub(r"/\*.*?\*/", "", text, flags=re.S)
    return re.sub(r'\$?@?"(?:[^"\\\n]|\\.)*"', '""', text)


SAVES = os.path.join(ITEMS, "Backend", "Saves")


def built_family():
    """the files that build and store built items: src\\Items without Templates (template items keep the game's own
    save component, switched off) and without Saves (the saving of mod items reads those switched-off components to
    make a save's full form, and is checked on its own below)"""
    out = []
    for p in glob.glob(os.path.join(ITEMS, "**", "*.cs"), recursive=True):
        if os.sep + "Templates" + os.sep in p or os.path.normcase(p).startswith(os.path.normcase(SAVES) + os.sep):
            continue
        out.append(p)
    return sorted(out)


def method(text, name):
    """the body of the first method with this name"""
    m = re.search(r"\b" + name + r"\s*\([^)]*\)\s*\{", text)
    if not m:
        return None
    depth, i = 0, m.end() - 1
    for j in range(i, len(text)):
        if text[j] == "{":
            depth += 1
        elif text[j] == "}":
            depth -= 1
            if depth == 0:
                return text[i:j + 1]
    return None


class StorageRules(unittest.TestCase):
    def test_built_items_are_never_saved_objects(self):
        files = built_family()
        self.assertIn(STORAGE, files)
        for p in files:
            c = code(read(p))
            self.assertNotRegex(c, r"SerializableObjectRoot", os.path.relpath(p, ROOT) + " names SerializableObjectRoot")

    def test_saves_switch_a_built_items_save_component_on_only_for_the_full_pass(self):
        # the saving code (stage 2) may read a SerializableObjectRoot, and switch on only a mod item's own, switched-off
        # one for the full pass, putting it back in the same call. Stage 3 (BuiltRoots.cs) gives a built item the VendO
        # spawned one, in one place, switched off at once: the game's saves leave it out, the full pass keeps it
        files = sorted(glob.glob(os.path.join(SAVES, "*.cs")))
        self.assertTrue(files)
        for p in files:
            c = code(read(p))
            name = os.path.relpath(p, ROOT)
            adds = re.findall(r"AddComponent\s*<\s*(?:[\w.]+\.)?SerializableObjectRoot\s*>", c)
            self.assertNotRegex(c, r"AddComponent\s*\(\s*typeof\s*\(\s*(?:[\w.]+\.)?SerializableObjectRoot", name + " adds a SerializableObjectRoot")
            if os.path.basename(p) == "BuiltRoots.cs":
                self.assertEqual(len(adds), 1, "BuiltRoots.cs adds a save component in one place only")
                give = method(c, "Give") or ""
                self.assertRegex(give, r"var root = go\.AddComponent<SerializableObjectRoot>\(\);\s*root\.enabled = false;", "switched off at once")
                self.assertIn("go.GetComponent<TubeKitItem>() == null", give, "only on a built item")
                self.assertIn("s.Item.Definition.Template != null", give, "never on a template item, which has the game's own")
            else:
                self.assertEqual(adds, [], name + " adds a SerializableObjectRoot")
            enables = re.findall(r"\.enabled\s*=\s*true", c)
            if os.path.basename(p) == "SaveForms.cs":
                self.assertEqual(len(enables), 1, "SaveForms.cs switches a save component on in one place only, the full pass")
                self.assertRegex(c, r"if \(IsSwitchedOffModRoot\(s\)\) \{ s\.enabled = true; on\.Add\(s\); \}")
                body = method(c, "IsSwitchedOffModRoot") or ""
                self.assertIn("TemplateIds().Contains(id)", body, "a template item's own component")
                self.assertIn("if (BuiltRoots.IsBuilt(s)) return !s.ItemDef.IsEmpty;", body, "a built item's, only while it names its definition")
            else:
                self.assertEqual(enables, [], name + " switches something on")

    def test_stand_in_is_never_registered(self):
        c = code(read(STORAGE))
        for word in ("ContentTables.Add", "RegenerateItemDb", "RefId", "ExternalReference", "ItemDb"):
            self.assertNotIn(word, c, "ItemStorage.cs: the stand-in must not be registered (" + word + ")")
        self.assertIn("CreateInstance<ItemDef>", c)

    def test_spawn_lock_kept_off(self):
        c = code(read(STORAGE))
        prefix = method(c, "BeforeCanSpawnLock")
        self.assertIsNotNone(prefix, "the prefix on Storable.CanSpawnLock is gone")
        self.assertIn("__result = false", prefix)
        self.assertIn("compound", prefix, "a gun that carries the item keeps the game's answer")
        self.assertIn("TubeKitItem", prefix)
        stand_in = method(c, "StandIn")
        self.assertRegex(stand_in, r"if\s*\(\s*!LockGuard\s*\)\s*allowSpawnLock\.SetValue\(store,\s*false\)",
                         "without the prefix the stand-in must say no")
        self.assertIn("nameof(Storable.CanSpawnLock)", c)

    def test_storable_only_with_a_definition(self):
        c = code(read(STORAGE))
        add = method(c, "Add")
        self.assertIsNotNone(add)
        i_def, i_add = add.find("StandIn("), add.find("AddComponent<Storable>")
        self.assertTrue(0 <= i_def < i_add, "the definition is made before the Storable is added")
        self.assertRegex(add[i_def:i_add], r"if\s*\(\s*def\s*==\s*null\s*\)", "no Storable without a definition")
        self.assertIn("StorableDef = def", add)
        self.assertEqual(code(read(os.path.join(ITEMS, "Backend", "ItemBuilder.cs"))).count("AddComponent<Storable>"), 0,
                         "ItemBuilder adds a Storable only through ItemStorage.Add")

    def test_definition_set_after_awake(self):
        # Storable.Awake reads no definition for a built item, so the stand-in is set after it: in Build once the item
        # is active, and in TubeKitItem.Start for an item switched on later
        builder = code(read(os.path.join(ITEMS, "Backend", "ItemBuilder.cs")))
        runtime = code(read(os.path.join(ITEMS, "Backend", "ItemRuntime.cs")))
        build = method(builder, "Build")
        self.assertLess(build.find("root.SetActive(true)"), build.find("ItemStorage.Fit("))
        self.assertIn("ItemStorage.Fit(this)", method(runtime, "Start"))

    def test_feature_booted_and_guarded(self):
        boot = code(read(os.path.join(ITEMS, "ItemsBoot.cs")))
        self.assertIn("ItemStorage.Boot()", boot)
        builder = code(read(os.path.join(ITEMS, "Backend", "ItemBuilder.cs")))
        self.assertRegex(builder, r"ItemStorage\.Status\.IsAvailable\)\s*Safe\.Run\(")

    def test_toggled_nodes_hidden_in_pocket_pictures(self):
        # the pocket's picture (ProxyRendererCreator) skips a renderer with a HideInProxyRenderer on it or on a parent up
        # to the item: every node a toggle shows gets one, so a lit light's beam is not drawn in a pocket
        live = method(code(read(os.path.join(ITEMS, "Backend", "ItemBuilder.cs"))), "BuildLive")
        self.assertIsNotNone(live)
        self.assertRegex(live, r"ShowWhen\s*!=\s*null[^;]*\)\s*\n?\s*\w+\.Value\.AddComponent<HideInProxyRenderer>\(\)")
        stage = read(os.path.join(HERE, "mod", "SelfTestStorage.cs"))
        self.assertIn("stored while lit: the pocket's picture", stage)

    def test_storage_stage_is_built(self):
        mod = os.path.join(HERE, "mod")
        src = read(os.path.join(mod, "build_mod.py"))
        for p in glob.glob(os.path.join(mod, "*.cs")):
            self.assertIn('"' + os.path.basename(p) + '"', src, os.path.basename(p) + " is not compiled by build_mod.py")
        self.assertIn("Storage(run, lightSpec", read(os.path.join(mod, "SelfTestItems.cs")))


if __name__ == "__main__":
    unittest.main()
