"""Offline checks of mod items in saves, stages 1, 2, 4, and 5 (src\\Items\\Backend\\Saves). Nothing here runs the game.

    python tests\\saves\\test_saves.py

- The reader (check_saves.py) on made-up data folders: a clean one passes, a game file that names a mod fails, and
  companions are checked for their form, their path, their stamps, and their versions.
- The guards' source: they patch the game's one restore and SetRounds, never change the game's own saved group (they
  read it through a copy), are booted before the Items module's own checks, and the backups only copy profile folders,
  into TubeKit\\Backups.
- The player's part (SaveProfiles.cs): it patches the game's write and read of three profile files and the two restores,
  changes no object of the game's, writes only its own files, and says a file is complete when it no longer has a mod
  item.
- Stage 5 (HubSaves.cs): a chip's saved items and a profile's uploads never name a mod's ID in the game's files, the
  guards are on whatever the switch, the record of uploads is TubeKit's own file, and the reader checks all three.
The in-game proof is the suite "saves" of tests\\saves\\mod, and for the player's part the suites templates-player and
templates-player-restart of tests\\templates\\mod with saves-missing of tests\\saves\\mod (run_pair.py runs them all).
"""
import glob
import gzip
import hashlib
import json
import os
import re
import shutil
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
SAVES = os.path.join(ROOT, "src", "Items", "Backend", "Saves")
sys.path.insert(0, HERE)
import check_saves  # noqa: E402

GUN = {"Objects": [{"ItemDef": "extref://footlong.base/M4A1", "Transform": {"Position": [0, 0, 0], "Rotation": [0, 0, 0, 1]},
                    "InstanceSeed": 5, "Components": [{"Id": "Main", "State": {"Barrels": [{"Chamber": {"LoadedRound": "extref://footlong.base/Round_556x45mm_FMJ_M193", "Fired": False}}], "Version": 0}}]}],
       "Affixments": [], "GridSize": [5, 2], "Version": 0}


def write_gz(path, obj_or_bytes):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    raw = obj_or_bytes if isinstance(obj_or_bytes, bytes) else json.dumps(obj_or_bytes).encode("utf-8")
    with open(path, "wb") as f:
        f.write(gzip.compress(raw))
    return raw


def stamp(raw):
    return "sha256:" + hashlib.sha256(raw).hexdigest()


class Reader(unittest.TestCase):
    def setUp(self):
        self.root = tempfile.mkdtemp(prefix="tk_saves_")

    def tearDown(self):
        shutil.rmtree(self.root, ignore_errors=True)

    def p(self, *parts):
        return os.path.join(self.root, *parts)

    def companion(self, game_rel, raw=None, **over):
        kind = "vault-object" if not game_rel or game_rel.startswith("Vault/") else "component"
        doc = {"format": 1, "kind": kind,
               "game": game_rel,
               "versions": [{"stamp": stamp(raw) if raw is not None else None, "written": "2026-12-17T01:00:00Z",
                             "tubekit": "0.3.0", "mods": [{"key": "tubekit.test.sidearm", "name": "Sidearm"}],
                             "full": {"Objects": []}}]}
        if kind == "component":
            doc["type"] = "Footlong.InventoryManager+InventorySaveData"
            doc["versions"][0]["dataVersion"] = 0
        rel = game_rel or "Vault/Objects/AllMod_20261217010000.json.gz"
        doc["name"] = rel.rsplit("/", 1)[-1][:-len(".json.gz")]
        doc.update(over)
        name = check_saves.expected_companion(rel)
        write_gz(self.p(*name.split("/")), doc)
        return doc

    def run_check(self, allow=()):
        return check_saves.check(self.root, allow)

    def test_clean_folder_passes(self):
        write_gz(self.p("SaveData", "Profile0", "footlong.base", "Inventory.json.gz"), {"Version": 0, "Data": {"DumpQueue": [GUN]}})
        write_gz(self.p("Vault", "Objects", "M4A1_20261217010000.json.gz"), GUN)
        problems, notes, counts = self.run_check()
        self.assertEqual(problems, [])
        self.assertEqual(counts["game_files"], 2)
        self.assertEqual(counts["content_ids"], 4)

    def test_mod_id_in_a_game_file_fails(self):
        bad = json.loads(json.dumps(GUN))
        bad["Objects"][0]["Components"][0]["State"]["Barrels"][0]["Chamber"]["LoadedRound"] = "extref://tubekit.test.sidearm/Item/Sidearm9"
        write_gz(self.p("SaveData", "Profile0", "footlong.base", "PlayerHubState.json.gz"), {"Version": 0, "Data": {"PlayerState": {"HoldingInHandRight": {"State": bad}}}})
        problems, _, _ = self.run_check()
        self.assertEqual(len(problems), 1)
        self.assertIn("extref://tubekit.test.sidearm/Item/Sidearm9", problems[0])
        self.assertIn("LoadedRound", problems[0])
        self.assertEqual(self.run_check(allow=["tubekit.test.sidearm"])[0], [])

    def test_backups_and_companions_are_not_game_files(self):
        bad = json.loads(json.dumps(GUN))
        bad["Objects"][0]["ItemDef"] = "extref://tubekit.test.sidearm/Item/SidearmPistol"
        write_gz(self.p("TubeKit", "Backups", "20261217-010000", "SaveData", "Profile0", "footlong.base", "Inventory.json.gz"), {"Data": {"DumpQueue": [bad]}})
        problems, _, counts = self.run_check()
        self.assertEqual(problems, [])
        self.assertEqual(counts["game_files"], 0)

    def test_unreadable_game_file_fails(self):
        os.makedirs(self.p("Vault", "Objects"))
        with open(self.p("Vault", "Objects", "Broken_1.json.gz"), "wb") as f:
            f.write(b"not gzip")
        problems, _, _ = self.run_check()
        self.assertEqual(len(problems), 1)
        self.assertIn("cannot be read", problems[0])

    def test_companion_that_applies(self):
        raw = write_gz(self.p("Vault", "Objects", "Pistol_20261217010000.json.gz"), GUN)
        self.companion("Vault/Objects/Pistol_20261217010000.json.gz", raw)
        problems, notes, counts = self.run_check()
        self.assertEqual(problems, [])
        self.assertEqual(counts["companions"], 1)
        self.assertTrue(any("applies" in n for n in notes), notes)

    def test_stale_and_older_versions_are_said_not_failed(self):
        raw = write_gz(self.p("SaveData", "Profile0", "footlong.base", "Inventory.json.gz"), {"Version": 0, "Data": {}})
        doc = self.companion("SaveData/Profile0/footlong.base/Inventory.json.gz", b"an earlier file")
        problems, notes, _ = self.run_check()
        self.assertEqual(problems, [])
        self.assertTrue(any("stale" in n for n in notes), notes)
        older = dict(doc["versions"][0], stamp=stamp(raw))
        self.companion("SaveData/Profile0/footlong.base/Inventory.json.gz", b"newest", versions=[dict(doc["versions"][0]), older])
        problems, notes, _ = self.run_check()
        self.assertEqual(problems, [])
        self.assertTrue(any("older version matches" in n for n in notes), notes)

    def test_orphan_is_said(self):
        self.companion("Vault/Objects/Gone_20261217010000.json.gz", b"x")
        problems, notes, _ = self.run_check()
        self.assertEqual(problems, [])
        self.assertTrue(any("orphan" in n for n in notes), notes)

    def test_all_mod_vault_entry(self):
        self.companion(None)
        problems, notes, _ = self.run_check()
        self.assertEqual(problems, [])
        self.assertTrue(any("all mod items" in n for n in notes), notes)

    def test_malformed_companions_fail(self):
        cases = [
            ("format", {"format": 2}, "format"),
            ("kind", {"kind": "save"}, "kind"),
            ("too many versions", {"versions": [{"stamp": stamp(b"x"), "written": "t", "mods": [], "full": {}}] * 9}, "versions"),
            ("no versions", {"versions": []}, "versions"),
            ("bad stamp", {"versions": [{"stamp": "md5:00", "written": "t", "mods": [], "full": {}}]}, "stamp"),
            ("bad mods", {"versions": [{"stamp": stamp(b"x"), "written": "t", "mods": ["Sidearm"], "full": {}}]}, "mods"),
            ("no full", {"versions": [{"stamp": stamp(b"x"), "written": "t", "mods": []}]}, "full"),
            ("outside", {"game": "../SaveData/Profile0/x.json.gz"}, "not a path"),
        ]
        for label, over, word in cases:
            with self.subTest(label):
                shutil.rmtree(self.p("TubeKit"), ignore_errors=True)
                self.companion("Vault/Objects/A_1.json.gz", b"x", **over)
                problems, _, _ = self.run_check()
                self.assertTrue(any(word in p for p in problems), (label, problems))

    def test_a_long_name_has_a_short_companion(self):
        long_rel = "Vault/Objects/TubeKitTemplatesTest_G17Gen3_holding_TestMag33_with_TestRound9Hot.json.gz"
        stem = check_saves.stem_of(long_rel)
        self.assertEqual(len(stem), 33)
        self.assertTrue(stem.startswith("TubeKitTemplatesTes") and "~" in stem)
        self.assertEqual(check_saves.stem_of("Vault/Objects/Short_1.json.gz"), "Short_1")
        raw = write_gz(self.p(*long_rel.split("/")), GUN)
        self.companion(long_rel, raw)
        problems, notes, _ = self.run_check()
        self.assertEqual(problems, [])
        self.assertTrue(any("applies" in n for n in notes), notes)

    def test_companion_at_the_wrong_path_fails(self):
        doc = {"format": 1, "kind": "vault-object", "game": "Vault/Objects/A_1.json.gz",
               "versions": [{"stamp": stamp(b"x"), "written": "t", "mods": [], "full": {}}]}
        write_gz(self.p("TubeKit", "Saves", "Vault", "Objects", "B_2.tubekit.json.gz"), doc)
        problems, _, _ = self.run_check()
        self.assertTrue(any("would have the companion" in p for p in problems), problems)

    def test_all_mod_entry_must_be_a_vault_object_without_stamp(self):
        doc = {"format": 1, "kind": "component", "game": None,
               "versions": [{"stamp": stamp(b"x"), "written": "t", "mods": [], "full": {}}]}
        write_gz(self.p("TubeKit", "Saves", "Vault", "Objects", "C_3.tubekit.json.gz"), doc)
        problems, _, _ = self.run_check()
        self.assertTrue(any("only a vault entry" in p for p in problems), problems)
        self.assertTrue(any("must be null" in p for p in problems), problems)

    def test_profile_companion_that_says_complete(self):
        rel = "SaveData/Profile0/footlong.base/PlayerHubState.json.gz"
        raw = write_gz(self.p(*rel.split("/")), {"Version": 0, "Data": {"PlayerState": None}})
        doc = self.companion(rel, raw)
        doc["type"] = "Footlong.HubPlayerStateSaver+SavedPlayerHubState"
        complete = dict(doc["versions"][0], full=None, mods=[])
        self.companion(rel, raw, type=doc["type"], versions=[complete, dict(doc["versions"][0], stamp=stamp(b"older"))])
        problems, notes, _ = self.run_check()
        self.assertEqual(problems, [])
        self.assertTrue(any("complete as the game wrote it" in n for n in notes), notes)

    def test_profile_companion_needs_its_type_and_data_version(self):
        rel = "SaveData/Profile0/footlong.base/Inventory.json.gz"
        raw = write_gz(self.p(*rel.split("/")), {"Version": 0, "Data": {}})
        doc = self.companion(rel, raw)
        del doc["type"]
        self.companion(rel, raw, **{k: v for k, v in doc.items() if k != "type"})
        name = check_saves.expected_companion(rel)
        no_type = dict(doc)
        write_gz(self.p(*name.split("/")), no_type)
        problems, _, _ = self.run_check()
        self.assertTrue(any("names its type" in p for p in problems), problems)
        doc["type"] = "Footlong.InventoryManager+InventorySaveData"
        doc["versions"] = [dict(doc["versions"][0])]
        del doc["versions"][0]["dataVersion"]
        write_gz(self.p(*name.split("/")), doc)
        problems, _, _ = self.run_check()
        self.assertTrue(any("dataVersion" in p for p in problems), problems)

    def test_only_a_component_may_say_complete(self):
        raw = write_gz(self.p("Vault", "Objects", "A_1.json.gz"), GUN)
        doc = self.companion("Vault/Objects/A_1.json.gz", raw)
        doc["versions"][0]["full"] = None
        write_gz(self.p(*check_saves.expected_companion("Vault/Objects/A_1.json.gz").split("/")), doc)
        problems, _, _ = self.run_check()
        self.assertTrue(any(".full is not the saved object" in p for p in problems), problems)

    # ---------------------------------------------------------------------------------------- stage 5: chips and uploads
    CHIP = {"Objects": [{"ItemDef": "extref://footlong.base/Module_CHIP", "Transform": {"Position": [0, 0, 0], "Rotation": [0, 0, 0, 1]},
                         "InstanceSeed": 7, "Components": [{"Id": "Main", "State": {"StoredItems": ["extref://footlong.base/G17Gen3"], "StoredApps": []}}]}],
            "Affixments": [], "Version": 0}

    def record(self, profile, ids, **over):
        doc = {"format": 1, "kind": "uploads", "tubekit": "0.3.0", "items": ids}
        doc.update(over)
        write_gz(self.p("TubeKit", "Saves", "SaveData", profile, "tubekit", "Uploads.json.gz"), doc)

    def test_chips_and_uploads_of_the_game_pass(self):
        write_gz(self.p("SaveData", "Profile0", "footlong.base", "Inventory.json.gz"), {"Version": 0, "Data": {"DumpQueue": [self.CHIP]}})
        write_gz(self.p("SaveData", "Profile0", "footlong.base", "VendOS.json.gz"), {"Version": 0, "Data": {"UploadedItems": ["extref://footlong.base/G17Gen3"]}})
        problems, _, counts = self.run_check()
        self.assertEqual(problems, [])
        self.assertEqual((counts["chips"], counts["upload_files"]), (1, 1))

    def test_a_mod_item_on_a_chip_fails_and_is_named_as_a_chip(self):
        bad = json.loads(json.dumps(self.CHIP))
        bad["Objects"][0]["Components"][0]["State"]["StoredItems"].append("extref://tubekit.test.hub/Item/LootMag")
        write_gz(self.p("SaveData", "Profile0", "footlong.base", "PlayerHubState.json.gz"), {"Version": 0, "Data": {"PlayerState": {"Pockets": [{"State": bad}]}}})
        problems, _, _ = self.run_check()
        self.assertEqual(len(problems), 2, problems)
        self.assertTrue(any("a chip's saved items name the mod's extref://tubekit.test.hub/Item/LootMag" in x for x in problems), problems)

    def test_a_mod_upload_in_the_games_file_fails(self):
        write_gz(self.p("SaveData", "Profile0", "footlong.base", "VendOS.json.gz"),
                 {"Version": 0, "Data": {"UploadedItems": ["extref://footlong.base/G17Gen3", "extref://tubekit.test.hub/Item/LootMag"]}})
        problems, _, _ = self.run_check()
        self.assertTrue(any("the uploaded items name the mod's extref://tubekit.test.hub/Item/LootMag" in x for x in problems), problems)
        self.assertEqual(self.run_check(allow=["tubekit.test.hub"])[0], [])

    def test_the_record_of_uploads(self):
        write_gz(self.p("SaveData", "Profile0", "footlong.base", "VendOS.json.gz"), {"Version": 0, "Data": {"UploadedItems": []}})
        self.record("Profile0", ["extref://tubekit.test.hub/Item/LootMag", "extref://gone.mod/Item/Gone"])
        problems, notes, counts = self.run_check()
        self.assertEqual(problems, [])
        self.assertEqual((counts["upload_records"], counts["companions"]), (1, 0))
        self.assertTrue(any("keeps 2 uploaded mod item(s)" in n for n in notes), notes)
        # a profile the game made anew
        self.record("Profile1", ["extref://tubekit.test.hub/Item/LootMag"])
        problems, notes, _ = self.run_check()
        self.assertEqual(problems, [])
        self.assertTrue(any("Profile1/footlong.base/VendOS.json.gz is gone" in n for n in notes), notes)

    def test_malformed_records_fail(self):
        write_gz(self.p("SaveData", "Profile0", "footlong.base", "VendOS.json.gz"), {"Version": 0, "Data": {"UploadedItems": []}})
        for over, why in (({"kind": "vault-object"}, "not TubeKit's record"), ({"items": "x"}, "items must be a list"),
                          ({"items": ["extref://footlong.base/G17Gen3"]}, "is the game's"),
                          ({"items": ["extref://a.b/Item/X", "extref://a.b/Item/X"]}, "named twice"), ({"items": [5]}, "is not a content ID")):
            with self.subTest(why):
                self.record("Profile0", [], **over)
                problems, _, _ = self.run_check()
                self.assertTrue(any(why in x for x in problems), problems)

    # ---------------------------------------------------------------------------------------- custom campaigns
    def campaigns(self, profile, **over):
        doc = {"format": 1, "kind": "campaigns", "tubekit": "0.4.0",
               "choice": {"campaign": "extref://tubekit.test.campaigns/FacilityCampaign/Gauntlet",
                          "loadout": "extref://tubekit.test.campaigns/FacilityLoadout/Gauntlet.Breacher",
                          "freePlayCampaign": "extref://tubekit.test.campaigns/FacilityCampaign/Gauntlet", "freePlayStage": 1},
               "campaigns": {"extref://tubekit.test.campaigns/FacilityCampaign/Gauntlet":
                             {"runs": 2, "deaths": 0, "finishes": 1, "deepestStage": 4, "bestScore": 900}}}
        doc.update(over)
        write_gz(self.p("TubeKit", "Saves", "SaveData", profile, "tubekit", "Campaigns.json.gz"), doc)

    def test_the_record_of_campaigns(self):
        write_gz(self.p("SaveData", "Profile0", "footlong.base", "FacilityPrefs.json.gz"),
                 {"Version": 0, "Data": {"campaignCampaign": "extref://footlong.base/FacilityCampaign/FCampaign_Main", "campaignLoadout": None}})
        self.campaigns("Profile0")
        problems, notes, counts = self.run_check()
        self.assertEqual(problems, [])
        self.assertEqual((counts["campaign_records"], counts["companions"]), (1, 0))
        self.assertTrue(any("1 campaign(s) with a record" in n for n in notes), notes)

    def test_a_custom_campaign_in_the_panels_file_fails(self):
        write_gz(self.p("SaveData", "Profile0", "footlong.base", "FacilityPrefs.json.gz"),
                 {"Version": 0, "Data": {"campaignCampaign": "extref://tubekit.test.campaigns/FacilityCampaign/Gauntlet"}})
        problems, _, _ = self.run_check()
        self.assertTrue(any("names a custom campaign's extref://tubekit.test.campaigns/FacilityCampaign/Gauntlet" in x for x in problems), problems)

    def test_malformed_campaign_records_fail(self):
        for over, why in (({"kind": "uploads"}, "not TubeKit's record of campaigns"), ({"choice": 3}, "choice must be an object"),
                          ({"choice": {"campaign": "Gauntlet"}}, "is not a content ID"),
                          ({"campaigns": {"extref://footlong.base/FacilityCampaign/FCampaign_Main": {"runs": 1, "deaths": 0, "finishes": 0, "deepestStage": 1, "bestScore": 0}}},
                           "is not a custom campaign's content ID"),
                          ({"campaigns": {"extref://a.b/FacilityCampaign/X": {"runs": 1, "deaths": 2, "finishes": 0, "deepestStage": 1, "bestScore": 0}}},
                           "more deaths or finishes than runs"),
                          ({"campaigns": {"extref://a.b/FacilityCampaign/X": {"runs": -1}}}, "must be whole numbers")):
            with self.subTest(why):
                self.campaigns("Profile0", **over)
                problems, _, _ = self.run_check()
                self.assertTrue(any(why in x for x in problems), problems)

    def test_command_line(self):
        write_gz(self.p("Vault", "Objects", "M4A1_1.json.gz"), GUN)
        self.assertEqual(check_saves.main([self.root]), 0)
        self.assertEqual(check_saves.main([self.p("missing")]), 2)


def read(path):
    with open(path, encoding="utf-8") as f:
        return f.read()


def code(text):
    """the C# text without its comments and string literals"""
    text = re.sub(r"//[^\n]*", "", text)
    text = re.sub(r"/\*.*?\*/", "", text, flags=re.S)
    return re.sub(r'\$?@?"(?:[^"\\\n]|\\.)*"', '""', text)


def method(text, name):
    m = re.search(r"\b" + re.escape(name) + r"\s*\([^)]*\)\s*(?:where\s+\w+\s*:\s*\w+\s*)?\{", text)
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


class GuardSource(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.guards = code(read(os.path.join(SAVES, "SaveGuards.cs")))
        cls.backups = code(read(os.path.join(SAVES, "SaveBackups.cs")))

    def test_patches(self):
        self.assertIn("nameof(ObjectSerialization.RestoreObjects)", self.guards)
        self.assertIn("nameof(RoundHolder.SetRounds)", self.guards)
        self.assertIn("nameof(BeforeRestore)", self.guards)
        self.assertIn("nameof(AfterRestore)", self.guards)

    def test_the_games_group_is_never_changed(self):
        before = method(self.guards, "BeforeRestore")
        self.assertIsNotNone(before)
        # the game's group is only read: everything is added to a new CompoundObjectState, then handed in its place
        self.assertIn("new CompoundObjectState(", before)
        self.assertIn("state = copy", before)
        for word in ("state.Affixments.Add", "state.Affixments.Remove", "state.Objects.Add", "state.Objects.Remove",
                     "state.Objects[", "objects.Remove", "objects.Add", "objects[i] ="):
            self.assertNotIn(word, before, word)
        self.assertNotRegex(before, r"\.(Components|Affixments|Objects|ObjectIndices)\s*=(?!=)")

    def test_nothing_happens_for_a_known_group(self):
        before = method(self.guards, "BeforeRestore")
        # with no unknown object and no empty component, the group goes to the game as it is
        cond = before.find("if (unknownAt.Count == 0 && !emptyComponent && replaced == null)")
        self.assertGreater(cond, 0)
        self.assertLess(before.find("return;", cond), before.find("var copy", cond))

    def test_rounds_only_while_restoring(self):
        self.assertRegex(method(self.guards, "BeforeSetRounds"), r"!ObjectSerialization\.IsDeserializing\)\s*return")

    def test_booted_before_the_items_checks(self):
        boot = method(code(read(os.path.join(ROOT, "src", "Items", "ItemsBoot.cs"))), "Boot")
        self.assertLess(boot.find("SaveGuards.Boot()"), boot.find("ItemsGame.Probe()"))
        self.assertLess(boot.find("SaveBackups.Boot()"), boot.find("ItemsGame.Probe()"))

    def test_backups_copy_profiles_into_tubekits_folder_only(self):
        self.assertIn('"TubeKit", "Backups"', read(os.path.join(SAVES, "SaveBackups.cs")))
        self.assertIn(r'@"^Profile\d+$"', read(os.path.join(SAVES, "SaveBackups.cs")))
        copy = method(self.backups, "CopyTree")
        self.assertIn("File.Copy(", copy)
        self.assertNotIn("File.Delete", self.backups)
        self.assertNotIn("Directory.Delete", self.backups)
        self.assertNotIn("File.Move", self.backups)

    def test_vault_loads_are_not_counted(self):
        self.assertIn("nameof(VaultListItemSpawnerPage.LoadObject)", self.backups)
        self.assertRegex(method(self.backups, "LeftOut"), r"vaultLoad\s*>\s*0")

    def test_wrapper_hands_the_game_its_own_settings(self):
        j = code(read(os.path.join(SAVES, "SaveJson.cs")))
        wrap = method(j, "Wrap")
        # the game's function is called, and only in full mode is anything added to what it made
        self.assertRegex(wrap, r"var s = g\(\);\s*if \(fullMode > 0 && s != null\) s\.Converters\.Add\(converter\);\s*return s;")
        self.assertRegex(j, r"bool CanConvert\(Type t\) =>\s*fullMode > 0 &&")
        full = method(j, "Full")
        self.assertRegex(full, r"fullMode\+\+;\s*try\s*\{[^}]*\}\s*finally\s*\{\s*fullMode--;")

    def test_full_pass_puts_everything_back(self):
        f = code(read(os.path.join(SAVES, "SaveForms.cs")))
        p = method(f, "Pass<T>")
        self.assertIn("finally", p)
        fin = p[p.index("finally"):]
        for word in ("s.enabled = false", "copying.SetValue(null, before)", "full--"):
            self.assertIn(word, fin)
        # never inside a pass or with the tests' switch on, and only inside a vault save unless the player's or a grid's
        wants = method(f, "WantsPass")
        self.assertRegex(wants, r"depth != 1 \|\| full > 0 \|\| Off > 0 \|\| !Status\.IsAvailable\) return false;")
        self.assertRegex(wants, r"if \(!anyScope && vault == 0\) return false;")
        self.assertIn("WantsPass(true)", method(f, "AfterPlayer"))
        self.assertIn("WantsPass(true)", method(f, "AfterGrid"))
        for other in ("AfterSaveObject", "AfterSaveScene", "AfterWearables"):
            self.assertNotIn("WantsPass(true)", method(f, other), other)

    def test_companions_live_in_tubekits_folder(self):
        c = read(os.path.join(SAVES, "SaveCompanions.cs"))
        self.assertIn('Path.Combine(DataFolder, "TubeKit", "Saves"', c)
        body = code(c)
        # TubeKit never writes or deletes a game file: every file it writes or deletes is a companion path
        for call in re.findall(r"File\.(?:Delete|Create|Move|WriteAll\w*)\(([^;]*)\);", body):
            self.assertRegex(call, r"^(path|tmp)\b", call)
        self.assertNotIn("VaultSystem.Save", re.sub(r"nameof\(VaultSystem\.\w+\)", "", body))

    def test_the_owners_wording(self):
        names = read(os.path.join(SAVES, "SaveNames.cs"))
        self.assertIn('internal const string Prefix = "Missing mods: ";', names)
        self.assertIn('Prefix + string.Join(", ", list.ToArray())', names)
        self.assertIn("StringComparer.OrdinalIgnoreCase).ThenBy(x => x, StringComparer.Ordinal)", names)
        lines = read(os.path.join(SAVES, "VaultLines.cs"))
        # the row: one line ending in an ellipsis; the page: wrapped, six lines, then a box that scrolls
        self.assertIn("TextWrappingModes.NoWrap", lines)
        self.assertIn("TextOverflowModes.Ellipsis", lines)
        self.assertIn("const int MaxLines = 6;", lines)
        self.assertIn("ScrollRect", lines)
        self.assertIn("LoadGameItemsOnly = true", lines)

    def test_quest_mod_names_from_retubeds_record(self):
        names = read(os.path.join(SAVES, "SaveNames.cs"))
        self.assertIn('Path.Combine(mods, "quest", "compiled", "h3mods.json")', names)
        self.assertIn('"recompdata", "mods", "quest", "compiled", "h3mods.json"', names)
        # RETUBED writes it there (recomp\release\modman.py compiled_dir, recomp\h3mod.py RECORD)
        h3 = os.path.normpath(os.path.join(ROOT, "..", "..", "recomp", "h3mod.py"))
        if os.path.isfile(h3):
            self.assertIn("RECORD = 'h3mods.json'", read(h3))
            self.assertIn("'expect': {'mods': expect}", read(h3))

    def test_plain_check_does_not_reference_tubekit(self):
        src = read(os.path.join(HERE, "plain", "SavesPlainCheck.cs"))
        self.assertNotRegex(src, r"using TubeKit")
        self.assertIn('Chainloader.PluginInfos.ContainsKey("retubed.tubekit")', src)
        self.assertIn('GetName().Name == "TubeKit"', src)
        b = read(os.path.join(HERE, "plain", "build_plain.py"))
        self.assertIn('!= "tubekit.dll"', b)

    def test_game_methods_found_by_their_parameters(self):
        # a method found by its name alone throws AmbiguousMatchException once the game (or TubeKit) has a second form
        # of it: every AccessTools.Method in the saving code names its parameter types
        for p in sorted(glob.glob(os.path.join(SAVES, "*.cs"))):
            c = code(read(p))
            for call in re.findall(r"AccessTools\.Method\(([^;]*?)\)\s*(?:;|\?\?|\))", c):
                parts = [x for x in re.split(r",(?![^<(\[]*[>)\]])", call)]
                self.assertGreaterEqual(len(parts), 3, os.path.basename(p) + ": AccessTools.Method(" + call + ") names no parameter types")

    def test_the_vault_part_is_behind_one_switch_that_is_off(self):
        sw = read(os.path.join(SAVES, "SaveSwitch.cs"))
        self.assertIn('Section = "Saves", Key = "ModItemsInVault"', sw)
        self.assertRegex(sw, r"config\.Bind\(Section, Key, false,")
        boot = method(code(sw), "BootVault")
        for b in ("SaveJson.Boot()", "SaveForms.Boot()", "SaveCompanions.Boot()", "VaultLines.Boot()", "SaveProfiles.Boot()"):
            self.assertIn(b, boot)
        # nothing else boots the vault part: ItemsBoot only asks the switch
        items = code(read(os.path.join(ROOT, "src", "Items", "ItemsBoot.cs")))
        self.assertIn("SaveSwitch.BootAtStart()", items)
        for f in glob.glob(os.path.join(ROOT, "src", "**", "*.cs"), recursive=True):
            if os.path.basename(f) == "SaveSwitch.cs":
                continue
            c = code(read(f))
            for b in ("SaveJson.Boot()", "SaveForms.Boot()", "SaveCompanions.Boot()", "VaultLines.Boot()", "SaveProfiles.Boot()"):
                self.assertNotIn(b, c, os.path.relpath(f, ROOT) + " boots the vault part")
        self.assertIn("SaveSwitch.Bind(Config)", read(os.path.join(ROOT, "src", "Core", "TubeKitPlugin.cs")))

    def test_suite_is_there(self):
        mod = os.path.join(HERE, "mod")
        with open(os.path.join(mod, "tubekit.json"), encoding="utf-8") as f:
            info = json.load(f)
        self.assertIn("saves", info.get("suites", []))
        self.assertTrue(os.path.isfile(os.path.join(mod, "src", "SelfTestSaves.cs")))


class PlayerSource(unittest.TestCase):
    """the player's part (SaveProfiles.cs) and what it adds to the others"""

    @classmethod
    def setUpClass(cls):
        cls.raw = read(os.path.join(SAVES, "SaveProfiles.cs"))
        cls.src = code(cls.raw)

    def test_patches(self):
        for name in ('"Footlong.Save.ISaveComponent.SaveToFile"', '"Footlong.Save.ISaveComponent.LoadFromFile"'):
            self.assertIn(name, self.raw)
        for name in ("nameof(Player.RestoreState)", "nameof(GridStorage.RestoreState)", "nameof(GridStorage.RestoreStateAsync)",
                     "nameof(AfterWrite)", "nameof(AfterRead)", "nameof(BeforePlayerRestore)", "nameof(BeforeGridRestore)"):
            self.assertIn(name, self.src)
        for t in ("Footlong.HubPlayerStateSaver+SavedPlayerHubState", "Footlong.InventoryManager+InventorySaveData",
                  "Footlong.Facility+InProgressRunSaveData"):
            self.assertIn('"%s"' % t, self.raw)
        f = code(read(os.path.join(SAVES, "SaveForms.cs")))
        self.assertIn("nameof(Player.SaveState), new[] { typeof(bool) }", f)
        self.assertIn("nameof(GridStorage.SaveState), Type.EmptyTypes", f)

    def test_the_games_objects_are_never_changed(self):
        player = method(self.src, "BeforePlayerRestore")
        self.assertIn("var copy = Clone(state);", player)
        self.assertIn("state = copy;", player)
        self.assertNotRegex(player, r"\bstate\.\w+\s*=(?!=)")
        for field in ("Wearables", "Pockets", "HoldingInHandLeft", "HoldingInHandRight"):
            self.assertIn("copy.%s = full.%s" % (field, field), player)
        # health and status effects stay the game's: the game sets HealthSaved on its object after the save
        self.assertNotIn("copy.HealthSaved", player)
        self.assertNotIn("copy.StatusEffects", player)
        grid = method(self.src, "BeforeGridRestore")
        self.assertIn("new List<GridStorage.SavedState.SavedItem>(state.items)", grid)
        self.assertIn("copy.items = items;", grid)
        self.assertNotRegex(grid, r"state\.items(\[[^\]]*\]\s*=(?!=)|\.Add|\.Remove|\.Insert|\.Clear|\s*=(?!=))")
        # a read fills a new object of its own, and the game's component is only walked
        read_ = method(self.src, "AfterRead")
        self.assertIn("Activator.CreateInstance(__instance.GetType(), true)", read_)
        self.assertIn("ser.Populate(r, fresh)", read_)
        self.assertNotIn("Populate(r, __instance)", read_)

    def test_only_its_own_files_are_written(self):
        for call in re.findall(r"File\.(?:Delete|Create|Move|WriteAll\w*)\(([^;]*)\);", self.src):
            self.assertRegex(call, r"^(path|tmp)\b", call)
        self.assertIn("SaveCompanions.CompanionFor(gameRel)", method(self.src, "WriteVersion"))
        self.assertNotIn("SaveToFile()", self.src)
        self.assertNotIn("SetDirty", self.src)

    def test_a_file_without_mod_items_is_said_complete(self):
        w = method(self.src, "AfterWrite")
        self.assertRegex(w, r"if \(swapped == 0\)\s*\{\s*if \(!File\.Exists\(path\)\) return;\s*WriteVersion\([^;]*, null\);")
        v = method(self.src, "WriteVersion")
        self.assertIn("NJValue.CreateNull()", v)
        self.assertIn("kept.Take(SaveCompanions.MaxVersions - 1)", v)
        self.assertIn('.Where(v => (string)v[""] != stamp)', v)
        r = method(self.src, "AfterRead")
        self.assertRegex(r, r'full\.Type == NJTokenType\.Null\) \{ LastRead = ""; return; \}')
        self.assertRegex(r, r"if \(dv != now\)")

    def test_the_scopes_settings_are_not_changed(self):
        j = code(read(os.path.join(SAVES, "SaveJson.cs")))
        fc = method(j, "FullComponent")
        self.assertIn("var ser = JsonSerializer.Create(scope);", fc)
        self.assertIn("ser.Converters.Add(converter);", fc)
        self.assertNotIn("scope.Converters", fc)
        self.assertRegex(fc, r"fullMode\+\+;\s*try\s*\{[^}]*\}\s*finally\s*\{\s*fullMode--;")
        self.assertIn("typeof(SavedPlayerState)", j)
        self.assertIn("typeof(GridStorage.SavedState.SavedItem)", j)

    def test_backups_copy_tubekits_files_of_the_profile(self):
        b = code(read(os.path.join(SAVES, "SaveBackups.cs")))
        copy = method(b, "Copy")
        self.assertIn('Path.Combine(RecompPaths.PersistentDataPath, "TubeKit", "Saves", relative)', read(os.path.join(SAVES, "SaveBackups.cs")))
        self.assertIn("CopyTree(companions,", copy)

    def test_the_switch_says_what_it_covers(self):
        sw = read(os.path.join(SAVES, "SaveSwitch.cs"))
        self.assertIn("in the hands, pockets, and quick belt, and in the InVentO", sw)

    def test_suites_and_config(self):
        tmod = os.path.join(ROOT, "tests", "templates", "mod")
        with open(os.path.join(tmod, "tubekit.json"), encoding="utf-8") as f:
            suites = json.load(f)["suites"]
        self.assertIn("templates-player", suites)
        self.assertIn("templates-player-restart", suites)
        self.assertTrue(os.path.isfile(os.path.join(tmod, "src", "SelfTestTemplatesPlayer.cs")))
        cfg = read(os.path.join(tmod, "config", "retubed.tubekit.cfg"))
        self.assertRegex(cfg, r"(?m)^\[Saves\]$")
        self.assertRegex(cfg, r"(?m)^ModItemsInVault = true$")
        with open(os.path.join(HERE, "mod", "tubekit.json"), encoding="utf-8") as f:
            self.assertIn("saves-missing", json.load(f)["suites"])
        pair = read(os.path.join(HERE, "run_pair.py"))
        for opt in ("--restart-suite", "--missing-project", "--missing-suite", "--config"):
            self.assertIn('"%s"' % opt, pair)

    def test_run_pair_command_line(self):
        sys.path.insert(0, HERE)
        import run_pair  # noqa: E402
        with self.assertRaises(SystemExit):
            run_pair.main(["--retubed", "x", "--project", "y", "--suite", "z", "--missing-project", "w"])


class ChipsAndUploadsSource(unittest.TestCase):
    """stage 5 (HubSaves.cs): the game's own files never name a mod's ID on a chip or in the uploads"""

    @classmethod
    def setUpClass(cls):
        cls.text = read(os.path.join(SAVES, "HubSaves.cs"))
        cls.src = code(cls.text)

    def test_patches(self):
        boot = method(self.src, "Boot")
        self.assertIn("nameof(CHIP.SaveState), new[] { typeof(SaveStateContext) }", boot)
        self.assertIn("nameof(CHIP.RestoreState), new[] { typeof(SaveStateContext), typeof(SavedStateBase) }", boot)
        for m in ("SaveToFile", "LoadFromFile", "Initialize"):
            self.assertIn('"Footlong.Save.ISaveComponent.' + m + '"', self.text)
        self.assertIn("finalizer: new HarmonyMethod(typeof(HubSaves), nameof(PutBackAfterWrite))", boot)

    def test_the_guards_are_on_whatever_the_switch(self):
        items = code(read(os.path.join(ROOT, "src", "Items", "ItemsBoot.cs")))
        boot = method(items, "Boot")
        self.assertIn("HubSaves.Boot()", boot)
        self.assertLess(boot.index("HubSaves.Boot()"), boot.index("SaveSwitch.BootAtStart()"))
        # the guards themselves never ask the switch; only TubeKit's own record does
        for m in ("AfterChipSave", "BeforeWrite", "PutBackAfterWrite"):
            self.assertNotIn("Recording", method(self.src, m), m)
            self.assertNotIn("VaultBooted", method(self.src, m), m)
        for m in ("AfterWrite", "AfterRead", "AfterInit"):
            self.assertIn("!Recording", method(self.src, m), m)
        self.assertIn("SaveSwitch.VaultBooted", self.src)

    def test_a_chip_keeps_its_mod_items_only_in_the_full_pass(self):
        save = method(self.src, "AfterChipSave")
        self.assertIn("SaveForms.InFullPass) return;", save)
        self.assertIn("!IsModId(r.RefId)", save)
        self.assertIn("SaveForms.MarkTouched()", save)
        forms = code(read(os.path.join(SAVES, "SaveForms.cs")))
        self.assertIn("if (HubSaves.IsOwnChip(s)) return true;", method(forms, "IsSwitchedOffModRoot"))
        p = forms[forms.index("internal static T Pass<T>"):]
        self.assertIn("if (IsSwitchedOffModRoot(s)) { s.enabled = true; on.Add(s); }", p[:p.index("finally")])

    def test_uploads_are_put_back_in_memory_and_kept_in_tubekits_folder_only(self):
        before = method(self.src, "BeforeWrite")
        self.assertIn("d.UploadedItems.Remove(r)", before)
        self.assertIn("d.UploadedItems.Add(r)", method(self.src, "PutBackAfterWrite"))
        self.assertIn('Path.Combine(RecompPaths.PersistentDataPath, "TubeKit", "Saves", rel, "tubekit", RecordName)', self.text)
        self.assertIn('RecordName = "Uploads.json.gz"', self.text)
        # the record only grows while the profile lives: a missing mod's uploads are kept
        after = method(self.src, "AfterWrite")
        self.assertNotIn(".Remove(", after)
        self.assertIn("ReadRecord(record)", after)
        # a profile the game makes anew starts the record anew, after a copy
        init = method(self.src, "AfterInit")
        self.assertIn("File.Exists(file)", init)
        self.assertIn('"TubeKit", "Backups"', self.text)
        self.assertLess(init.index("File.Copy("), init.index("File.Delete("))

    def test_a_mod_id_is_any_module_but_the_games_or_a_registered_mod_item(self):
        m = method(self.src, "IsModId")
        self.assertIn("module != VendoMath.GameModule", m)
        self.assertIn("TemplateDefs.All()", m)


class BaseRounds(unittest.TestCase):
    """by design: a mod round whose mod is missing loads as its base round"""

    def test_guards_rewrite_rounds_in_a_copy(self):
        g = code(read(os.path.join(SAVES, "SaveGuards.cs")))
        b = method(g, "BaseOf")
        self.assertIn("SaveNames.RoundBase(id)", b)
        self.assertIn("Known(b)", b)
        r = method(g, "Rewritten")
        self.assertIn("(JObject)state.DeepClone()", r)
        before = method(g, "BeforeRestore")
        self.assertIn("SerializedState = Rewritten(c.SerializedState, rewrite)", before)
        self.assertIn("ExternalReference.Create(b)", before)
        self.assertNotIn("c.SerializedState[", before)
        after = method(g, "AfterRestore")
        self.assertIn("SaveBackups.LeftOut(LastReplaced)", after)

    def test_the_book_keeps_round_bases_and_is_only_read_by_the_guards(self):
        n = code(read(os.path.join(SAVES, "SaveNames.cs")))
        self.assertIn("t.Kind == ItemKind.Round", method(n, "LiveRoundBases"))
        self.assertIn("Put(rounds, kv.Key, kv.Value)", method(n, "Refresh"))
        rb = method(n, "RoundBase")
        self.assertNotIn("Refresh(", rb)
        self.assertNotIn("Save(", rb)
        # the book is refreshed where TubeKit writes its own files for mod items (the switch on), not by the guards
        self.assertNotIn("SaveNames.Refresh", code(read(os.path.join(SAVES, "SaveGuards.cs"))))
        self.assertIn("SaveNames.Refresh()", method(code(read(os.path.join(SAVES, "SaveProfiles.cs"))), "AfterWrite"))
        self.assertIn("SaveNames.Refresh()", method(code(read(os.path.join(SAVES, "SaveCompanions.cs"))), "Write"))


class PlayerSuiteSource(unittest.TestCase):
    def test_restores_only_at_a_new_scenes_start(self):
        # a restore in the middle of a scene makes a hand let go first, which the game's drop does not survive on the
        # desktop: the suites restore through a level change that keeps the state, as the game itself does
        for f in (os.path.join(ROOT, "tests", "templates", "mod", "src", "SelfTestTemplatesPlayer.cs"), os.path.join(HERE, "mod", "src", "SelfTestSavesMissing.cs")):
            self.assertNotRegex(code(read(f)), r"\.RestoreState\(", os.path.basename(f))
        src = code(read(os.path.join(ROOT, "tests", "templates", "mod", "src", "SelfTestTemplatesPlayer.cs")))
        self.assertIn("SceneTransitionPlayerState.KeepLast", method(src, "Through"))


class DesktopHandsSource(unittest.TestCase):
    """the desktop run's hands: test code only, the same in every test plugin, and only for the player's suites"""

    FILES = [os.path.join(ROOT, "tests", "templates", "mod", "src", "SelfTestDesktopHands.cs"),
             os.path.join(HERE, "mod", "src", "SelfTestDesktopHands.cs"),
             os.path.join(HERE, "plain", "DesktopHands.cs")]

    def test_the_same_in_each_plugin(self):
        texts = [re.sub(r"namespace \w+", "namespace X", read(f)) for f in self.FILES]
        self.assertEqual(texts[0], texts[1])
        self.assertEqual(texts[0], texts[2])
        self.assertNotIn("using TubeKit", texts[0])
        ready = method(code(texts[0]), "Ready")
        self.assertIn("vel.GetValue(ve) != null) return;", ready)
        self.assertNotIn("enabled", ready)

    def test_installed_for_the_player_suites_only(self):
        kit = read(os.path.join(ROOT, "tests", "templates", "mod", "src", "SelfTestTemplatesKit.cs"))
        self.assertIn('DesktopHands.InstallFor(ModInfo.Guid, "templates-player", "templates-player-restart");', kit)
        self.assertIn('DesktopHands.InstallFor(ModInfo.Guid, "saves-missing");', read(os.path.join(HERE, "mod", "src", "SelfTestSaves.cs")))
        self.assertIn('"DesktopHands.cs"', read(os.path.join(HERE, "plain", "build_plain.py")))
        # never in the release build: the plugins' own main files do not name it
        for main in (os.path.join(ROOT, "tests", "templates", "mod", "src", "TemplatesTestMod.cs"), os.path.join(HERE, "mod", "src", "SavesTestMod.cs")):
            self.assertNotIn("DesktopHands", read(main))


if __name__ == "__main__":
    unittest.main()
