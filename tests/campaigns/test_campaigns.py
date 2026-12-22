"""The offline test of custom campaigns. Nothing here runs the game.

    python tests\\campaigns\\test_campaigns.py

It needs a RETUBED folder that has been set up once with mods on, named in the environment:
    TUBEKIT_RETUBED   the RETUBED folder (recompdata\\game, recompdata\\mods\\BepInEx, app\\tools\\roslyn, app\\dotnet)
Without it the compiled checks are skipped, and the Python and source checks still run.

- The reference checker (python\\tubekit_py\\campaignpkg.py) on every vector in tests\\campaigns\\vectors\\, against each
  vector's expected.json, and the vectors are what make_vectors.py writes.
- src\\Campaigns\\Backend\\CampaignFile.cs, CampaignRules.cs, and CampaignSeeds.cs, compiled with the item package's JSON
  reader and tests\\campaigns\\CampaignsOffline.cs on RETUBED's .NET: the same vectors give exactly the same messages,
  campaigns, and stages, the same stage seeds as the Python baker on a grid of campaign seeds and stage numbers, and its
  own checks (a campaign made in code gets the file's messages, the shape checks, the seed baking, the route rules).
- The baker: a few stage seeds pinned here, so neither implementation can drift with the other.
- The JSON schema (docs\\schemas\\tubekit.campaigns.v1.json) is valid JSON and names the same choices as the checker.
- The test mod's campaigns.json and stage_campaigns.json read with no error, and cover what the suites need.
- Source rules: the run hooks never take a random of Unity's or .NET's for a fixed stage (only the game's own
  DeterministicRandom on the stage's seed), the free play seed box is locked for a fixed stage, and a stage's loot and
  enemies hooks act only on the stage's own run.
"""
import glob
import json
import os
import subprocess
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
VECTORS = os.path.join(HERE, "vectors")
sys.path.insert(0, os.path.join(ROOT, "python"))
sys.path.insert(0, os.path.join(ROOT, "tools"))
sys.path.insert(0, os.path.join(ROOT, "tests"))
sys.path.insert(0, HERE)
import build  # noqa: E402
from test_api import retubed, runtime_dir, tools  # noqa: E402
from tubekit_py import campaignpkg as cp  # noqa: E402
import make_vectors  # noqa: E402

BACKEND = os.path.join(ROOT, "src", "Campaigns", "Backend")
SOURCES = [os.path.join(BACKEND, "CampaignFile.cs"), os.path.join(BACKEND, "CampaignRules.cs"), os.path.join(BACKEND, "CampaignSeeds.cs"),
           os.path.join(BACKEND, "CampaignStageFile.cs"), os.path.join(BACKEND, "CampaignStageJson.cs"),
           os.path.join(ROOT, "src", "Campaigns", "CampaignStageTypes.cs"),
           os.path.join(ROOT, "src", "Items", "Backend", "PackageJson.cs"), os.path.join(HERE, "CampaignsOffline.cs")]
SCHEMA = os.path.join(ROOT, "docs", "schemas", "tubekit.campaigns.v1.json")
MOD_FILE = os.path.join(HERE, "mod", "items", "campaigns.json")
STAGE_FILE = os.path.join(HERE, "mod", "items", "stage_campaigns.json")

# stage seeds pinned when the rule was written (SplitMix64 of the campaign seed and the stage number, modulo
# 2147483647): a change of either implementation that keeps the two equal still fails here
PINNED = {(0, 1): 1107679298, (42, 1): 1597658367, (1804289383, 3): 2083930640, (77, 1): 2058691839}


def vector_names():
    return sorted(os.path.basename(p)[:-len(".campaigns.json")] for p in glob.glob(os.path.join(VECTORS, "*.campaigns.json")))


def load(name, kind):
    with open(os.path.join(VECTORS, name + "." + kind + ".json"), encoding="utf-8") as f:
        return f.read() if kind == "campaigns" else json.load(f)


def seed_cases():
    seeds = [0, 1, 2, 42, 77, 255, 65536, 1804289383, 2147483646, 999999937]
    return {"seeds": [{"campaign": s, "stage": n} for s in seeds for n in (1, 2, 3, 7, 50, 99)]}


class PythonChecker(unittest.TestCase):
    def test_vectors_are_as_written(self):
        for path, text in make_vectors.files().items():
            with self.subTest(os.path.basename(path)):
                with open(path, encoding="utf-8") as f:
                    self.assertEqual(f.read(), text, "run make_vectors.py and review the expected files")

    def test_every_vector_as_expected(self):
        for name in vector_names():
            with self.subTest(name):
                exp = load(name, "expected")
                got = make_vectors.expect(load(name, "campaigns"))
                if exp.get("error") is True:
                    self.assertIsNotNone(got["error"])
                    self.assertTrue(got["error"].startswith("campaigns.json: "), got["error"])
                    continue
                self.assertEqual(got, exp)

    def test_pinned_seeds(self):
        for (s, n), want in PINNED.items():
            self.assertEqual(cp.stage_seed(s, n), want)
        self.assertTrue(all(0 <= cp.stage_seed(s, n) <= cp.MAX_SEED for s in (0, 7, 2147483646) for n in range(1, 100)))
        self.assertEqual(len({cp.stage_seed(42, n) for n in range(1, 100)}), 99)

    def test_bake_command(self):
        work = tempfile.mkdtemp(prefix="tubekit_campaigns_")
        path = os.path.join(work, "campaigns.json")
        with open(os.path.join(VECTORS, "ok_full.campaigns.json"), encoding="utf-8") as f:
            text = f.read()
        with open(path, "w", encoding="utf-8") as f:
            f.write(text)
        self.assertEqual(cp.main(["bake", path, "--campaign", "HabsGauntlet", "--seed", "77", "--only-random", "--write"]), 0)
        with open(path, encoding="utf-8") as f:
            data = json.load(f)
        stages = data["campaigns"][0]["stages"]
        self.assertEqual(data["campaigns"][0]["seed"], 77)
        self.assertEqual(stages[0]["seed"], 1804289383, "a fixed stage stays with --only-random")
        self.assertEqual(stages[1]["seed"], cp.stage_seed(77, 2))
        self.assertEqual(stages[2]["seed"], cp.stage_seed(77, 3))
        with open(path, encoding="utf-8") as f:
            doc = cp.read_and_check(f.read())
        self.assertIsNone(doc["error"])
        self.assertTrue(all(c["valid"] for c in doc["campaigns"]))
        self.assertEqual(cp.main([path]), 0)

    def test_price_is_money_only(self):
        def price(p, game=False):
            lo = {"game": "FLoadout_0_Scavenger"} if game else {"id": "L", "name": "L"}
            lo["price"] = p
            d = cp.read(json.dumps(make_vectors.doc(make_vectors.camp("C", [make_vectors.st(cp.UPPER_REACH)],
                                                                         loadouts=[lo, {"id": "K", "name": "K"}]))))
            self.assertIsNone(d["error"])
            los = d["campaigns"][0]["loadouts"]
            errors = [m[1] for m in d["messages"] if m[0] == "error"]
            return (los[0]["price"] if len(los) == 2 else None), errors
        key = "campaign C, loadout %s: "
        left = " The loadout is left out."
        for p in (0, 1, 1500, 2147483647, 1500.0):
            with self.subTest(p):
                self.assertEqual(price(p), (int(p), []))
        self.assertEqual(price(250, game=True), (250, []))
        for p in ({"meat": 10}, {"mustard": 1}, {"metal": 0}, {"money": 100, "meat": 5}, {"money": 0, "metal": 30000}):
            with self.subTest(p):
                self.assertEqual(price(p), (None, [key % "L" + cp.MONEY_ONLY_RULE + left]))
        self.assertEqual(price({"metal": 5}, game=True), (None, [key % "FLoadout_0_Scavenger" + cp.MONEY_ONLY_RULE + left]))
        for p in (-1, 1.5, "1500", [1500], {"money": 1500}, {}, True, None, 2147483648):
            with self.subTest(p):
                self.assertEqual(price(p), (None, [key % "L" + cp.PRICE_RULE + left]))
        for rule in (cp.PRICE_RULE, cp.MONEY_ONLY_RULE):
            self.assertNotIn(";", rule)
        self.assertIn("Meat, Mustard, and Metal", cp.MONEY_ONLY_RULE)

    def test_schema_price_is_money_only(self):
        with open(SCHEMA, encoding="utf-8") as f:
            schema = json.load(f)
        text = json.dumps(schema).lower()
        price = schema["$defs"]["price"]
        self.assertEqual(price.get("type"), "integer")
        self.assertEqual(price.get("minimum"), 0)
        for shape in schema["$defs"]["loadout"]["oneOf"]:
            self.assertEqual(shape["properties"]["price"]["$ref"], "#/$defs/price")
        for word in ("meat", "mustard", "metal"):
            self.assertNotIn('"%s"' % word, text, "no resource but Money is a campaign price")

    def test_schema_names_the_same_choices(self):
        with open(SCHEMA, encoding="utf-8") as f:
            schema = json.load(f)
        text = json.dumps(schema)
        for word in cp.EXTRACT_RULES + cp.DIFFICULTIES + cp.CARDS + [cp.FORMAT_NAME] + cp.PLACES + cp.PRESETS:
            self.assertIn('"%s"' % word, text)
        self.assertEqual(schema["$defs"]["placeWord"]["enum"], cp.PLACES)
        self.assertEqual(sorted(schema["$defs"]["loot"]["properties"]), sorted(cp.LOOT_KEYS))
        self.assertEqual(sorted(schema["$defs"]["enemies"]["properties"]), sorted(cp.ENEMY_KEYS))
        self.assertEqual(sorted(schema["$defs"]["loot"]["properties"]["add"]["items"]["properties"]), sorted(cp.ADD_KEYS))
        self.assertEqual(schema["properties"]["format"]["const"], cp.FORMAT_NAME)

    def test_the_test_mods_file(self):
        with open(MOD_FILE, encoding="utf-8") as f:
            text = f.read()
        folder = os.path.dirname(MOD_FILE)
        doc = cp.read_and_check(text, lambda rel: os.path.isfile(os.path.join(folder, rel)))
        self.assertIsNone(doc["error"])
        errors = [m for m in doc["messages"] if m[0] == "error"]
        self.assertEqual(errors, [])
        ids = [c["id"] for c in doc["campaigns"] if c["valid"]]
        self.assertEqual(ids, ["Gauntlet", "Proving", "Locked"])
        g = doc["campaigns"][0]
        # what the suites need, in one place
        self.assertEqual(g["stages"][0]["levels"], [cp.UPPER_REACH])
        self.assertIsNotNone(g["stages"][0]["seed"], "stage 1 is fixed")
        self.assertIsNone(g["stages"][1]["seed"], "stage 2 is random")
        self.assertEqual(len(g["stages"][1]["levels"]), 2, "stage 2 is a random pick")
        self.assertEqual([s["extract"] for s in g["stages"]], ["container", "none", "everything", "everything"])
        self.assertEqual(cp.next_of(g, 2), 4, "stage 2's next skips stage 3")
        self.assertEqual((g["stages"][0]["doorTo"], g["stages"][0]["doorCard"]), (3, "L1"))
        self.assertEqual(g["stages"][3]["levels"], [cp.UPPER_REACH], "a level repeats")
        priced = [lo for lo in g["loadouts"] if lo["price"]]
        self.assertEqual(len(priced), 1, "one loadout has a price")
        self.assertIsInstance(priced[0]["price"], int, "the price is Money, a plain number")
        self.assertTrue(any(it["item"].startswith("own:") for it in priced[0]["items"]), "the priced loadout holds a mod item")
        self.assertTrue(any(lo["price"] is None and lo["game"] is None for lo in g["loadouts"]), "a free own loadout")
        self.assertIsNotNone(g["banner"])
        self.assertIsNone(doc["campaigns"][2]["banner"])
        self.assertGreater(doc["campaigns"][2]["minPlayerLevel"], 1)
        self.assertTrue(all(s["loot"] is None and s["enemies"] is None for c in doc["campaigns"] for s in c["stages"]),
                        "the panel's three campaigns have no blocks: those are in stage_campaigns.json")

    def test_the_test_mods_stage_file(self):
        with open(STAGE_FILE, encoding="utf-8") as f:
            text = f.read()
        doc = cp.read_and_check(text)
        self.assertIsNone(doc["error"])
        self.assertEqual([m for m in doc["messages"] if m[0] != "info"], [])
        cp.check_own_items(doc, {"CampMag"})
        self.assertEqual([m for m in doc["messages"] if m[0] != "info"], [], "own:CampMag is an item of the test mod")
        c = doc["campaigns"][0]
        self.assertEqual(c["id"], "Stocked")
        s1, s2 = c["stages"]
        self.assertEqual([s1["levels"], s1["seed"]], [[cp.UPPER_REACH], 1804289383], "Gauntlet's first floor")
        self.assertEqual([s2["levels"], s2["seed"]], [[cp.UPPER_REACH], 1804289383], "the same floor again")
        self.assertEqual((s1["loot"]["base"], s1["loot"]["weather"]), ("none", False))
        self.assertEqual([a["place"] for a in s1["loot"]["add"]], [["vendo"], ["any"]])
        self.assertEqual(s1["loot"]["add"][1]["items"][0]["id"], "own:CampMag")
        self.assertEqual((s1["enemies"]["roomChance"], s1["enemies"]["hallMax"], s1["enemies"]["civilians"], s1["enemies"]["repopulate"]), (0, 0, False, False))
        self.assertEqual(s2["loot"]["add"][0]["item"], "GPistol_9mm_17rd_Magazine")
        self.assertIsNone(s2["enemies"])

    def test_names_against_a_listing(self):
        base = "extref://footlong.base/"
        listing = cp.Listing({"kind": "tubekit-content", "kinds": {
            "items": [{"id": base + "G17Gen3"}, {"id": base + "Item/PowerupCapsule_Health"}],
            "loot-assets": [{"id": base + "LootPatternDef/LP_SoloItem", "asset": "LP_SoloItem"}, {"id": base + "LT_Squlb", "asset": "LT_Squlb"}],
            "item-sources": [{"id": base + "LF_Revolvers", "asset": "LF_Revolvers"}],
            "loot-tables": [{"id": base + "FLT_Level2", "asset": "FLT_Level2",
                             "entries": ["VendO | LP_SoloItem | LF_Revolvers | weight 1 | budget 1", "Resource | LT_Squlb | no source | weight 3 | budget 1"]}],
            "facility-levels": [{"id": base + cp.OFFICES, "asset": cp.OFFICES, "lootTable": "FLT_Level2"}],
            "enemy-encounters": [{"id": base + "EE_A", "asset": "EE_A"}],
            "sosig-profiles": [{"id": base + "SP_A", "asset": "SP_A"}],
            "sosig-pools": [{"id": base + "SPP_A", "asset": "SPP_A"}]}})
        d = cp.read_and_check(json.dumps(make_vectors.doc(make_vectors.camp("C", [make_vectors.st(cp.OFFICES, loot={
            "remove": [{"place": "vendo", "loot": "LP_SoloItem", "items": "LF_Revolvers"}, {"place": "firearm", "loot": "LT_Squlb"},
                       {"loot": "LP_Nope"}],
            "weights": [{"loot": "LT_Squlb", "items": "LF_Nope", "weight": 2}],
            "add": [{"place": "vendo", "loot": "LP_SoloItem", "items": [{"id": "G17Gen3"}, {"id": "Nope"}]},
                    {"place": "any", "items": [{"id": "Nope2"}]}, {"place": "any", "item": "Item/PowerupCapsule_Health"},
                    {"place": "any", "loot": "LP_SoloItem", "items": "LF_Nope"}]},
            enemies={"rooms": {"encounters": [{"id": "EE_A"}, {"id": "EE_B"}]}, "halls": {"encounters": [{"id": "EE_C"}]},
                     "replace": [{"from": "SP_A", "to": [{"id": "SP_B"}]}, {"from": "SP_X", "to": [{"id": "SP_A"}]}],
                     "alert": {"pool": "SPP_B"}})]))))
        n = len(d["messages"])
        cp.check_names(d, listing)
        at = "campaign C, stage 1, "
        self.assertEqual([m[1] for m in d["messages"][n:]], [
            at + "loot: remove[1] matches no entry of the loot table of Offices, so it does nothing.",
            at + "loot: remove[2].loot LP_Nope is not a loot asset of this game, so the entry is left out.",
            at + "loot: weights[0].items LF_Nope is not an item source of this game, so the entry is left out.",
            at + "loot: Nope is not an item of this game or an installed mod, so it is left out.",
            at + "loot: Nope2 is not an item of this game or an installed mod, so it is left out.",
            at + "loot: add[1] has no item left, so the entry is left out.",
            at + "loot: add[3].items LF_Nope is not an item source of this game, so the entry is left out.",
            at + "enemies: rooms.encounters EE_B is not an enemy encounter of this game, so it is left out.",
            at + "enemies: halls.encounters EE_C is not an enemy encounter of this game, so it is left out.",
            at + "enemies: halls.encounters has no encounter left, so the level's own are kept.",
            at + "enemies: replace[0].to SP_B is not a Sosig profile of this game, so it is left out.",
            at + "enemies: replace[0] has no profile left, so the entry is left out.",
            at + "enemies: replace[1].from SP_X is not a Sosig profile of this game, so the entry is left out.",
            at + "enemies: alert.pool SPP_B is not a Sosig profile pool of this game, so the level's own is kept.",
        ])
        old = cp.read_and_check(json.dumps(make_vectors.doc(make_vectors.camp("C", [make_vectors.st(cp.OFFICES, loot={})]))))
        cp.check_names(old, cp.Listing({"kind": "tubekit-content", "kinds": {"items": []}}))
        self.assertEqual(old["messages"][-1][0], "info", "an older listing says it cannot check the names")

    def test_own_items_in_loot(self):
        d = cp.read(json.dumps(make_vectors.doc(make_vectors.camp("C", [make_vectors.st(cp.OFFICES, loot={
            "add": [{"place": "vendo", "item": "own:Hot9"}, {"place": "any", "items": [{"id": "own:Mag"}, {"id": "own:Gone"}, {"id": "G17Gen3"}]}]})]))))
        cp.check_own_items(d, {"Hot9", "Mag"})
        self.assertEqual(d["messages"], [["warning", "campaign C, stage 1, loot: own:Gone is not an item of this mod, so it is left out."]])


def compile_tool(r, work):
    t = tools(r)
    rt, ver = runtime_dir(t["dotnet"])
    refs = [os.path.join(rt, f) for f in sorted(os.listdir(rt)) if f.endswith(".dll") and build.is_managed(os.path.join(rt, f))]
    exe = os.path.join(work, "CampaignsOffline.dll")
    ok, errs, warns, text = build.compile_dll(refs, SOURCES, exe, build.find_csc(t["roslyn"]), t["dotnet"],
                                              extra=["-target:exe", "-langversion:latest", "-nullable:disable"])
    if not ok:
        raise AssertionError("the offline checks do not compile:\n" + ("\n".join(errs[:40]) or text))
    major = ver.split(".")[0] + ".0"
    with open(os.path.join(work, "CampaignsOffline.runtimeconfig.json"), "w", encoding="utf-8") as f:
        json.dump({"runtimeOptions": {"tfm": "net" + major, "framework": {"name": "Microsoft.NETCore.App", "version": ver}}}, f)
    return exe, warns


def run(r, exe, *args):
    t = tools(r)
    env = dict(os.environ, DOTNET_ROOT=os.path.dirname(t["dotnet"]), DOTNET_MULTILEVEL_LOOKUP="0", DOTNET_ROLL_FORWARD="Major",
               DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
    return subprocess.run([t["dotnet"], exe] + list(args), capture_output=True, encoding="utf-8", errors="replace", env=env)


@unittest.skipUnless(retubed(), "set TUBEKIT_RETUBED to a RETUBED folder")
class CSharpReader(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.work = tempfile.mkdtemp(prefix="tubekit_campaigns_")
        cls.exe, cls.warns = compile_tool(retubed(), cls.work)
        cls.checks = run(retubed(), cls.exe, "checks")
        print(cls.checks.stdout)
        res = run(retubed(), cls.exe, "read", VECTORS)
        if res.returncode != 0:
            raise AssertionError(res.stdout + res.stderr)
        cls.read = {x["name"]: x for x in (json.loads(ln) for ln in res.stdout.splitlines() if ln.strip())}
        path = os.path.join(cls.work, "seeds.json")
        cls.cases = seed_cases()
        with open(path, "w", encoding="utf-8") as f:
            json.dump(cls.cases, f)
        res = run(retubed(), cls.exe, "seeds", path)
        if res.returncode != 0:
            raise AssertionError(res.stdout + res.stderr)
        cls.seeds = [json.loads(ln) for ln in res.stdout.splitlines() if ln.strip()]

    def test_compiles_without_warnings(self):
        self.assertEqual(self.warns, [], "\n".join(self.warns))

    def test_own_checks_pass(self):
        failed = [ln for ln in self.checks.stdout.splitlines() if ln.startswith("FAIL")]
        self.assertEqual(failed, [], "\n".join(failed) or self.checks.stdout + self.checks.stderr)
        self.assertEqual(self.checks.returncode, 0, self.checks.stdout + self.checks.stderr)

    def test_every_vector_as_expected_and_as_python(self):
        self.assertEqual(sorted(self.read), vector_names())
        for name in vector_names():
            with self.subTest(name):
                exp = load(name, "expected")
                got = self.read[name]
                if exp.get("error") is True:
                    self.assertIsNotNone(got["error"])
                    self.assertTrue(got["error"].startswith("campaigns.json: "), got["error"])
                    continue
                mine = {"error": got["error"], "messages": got["messages"], "valid": got["valid"], "invalid": got["invalid"],
                        "stages": got["stages"]}
                self.assertEqual(mine, exp)

    def test_stage_seeds_as_python(self):
        self.assertEqual(len(self.seeds), len(self.cases["seeds"]))
        got = {(x["campaign"], x["stage"]): x["seed"] for x in self.seeds}
        for key, want in PINNED.items():
            if key in got:
                self.assertEqual(got[key], want)
        for c, g in zip(self.cases["seeds"], self.seeds):
            self.assertEqual(g["seed"], cp.stage_seed(c["campaign"], c["stage"]), c)


class SourceRules(unittest.TestCase):
    def read(self, *rel):
        with open(os.path.join(ROOT, *rel), encoding="utf-8") as f:
            return "\n".join(ln.split("//")[0] for ln in f.read().splitlines())

    def test_fixed_stages_draw_only_from_their_seed(self):
        code = self.read("src", "Campaigns", "Backend", "CampaignHooks.cs")
        for word in ("UnityEngine.Random", "System.Random", "new Random", "Random.Range", "Random.value"):
            self.assertNotIn(word, code)
        self.assertIn("new DeterministicRandom(seed)", code)

    def test_the_seed_box_follows_the_owners_rule(self):
        code = self.read("src", "Campaigns", "Backend", "CampaignHooks.cs")
        body = code[code.index("internal static void UpdateSeed"):]
        body = body[:body.index("\n        }\n")]
        self.assertIn("spec.Seed.HasValue", body, "the box locks only for a stage the creator fixed")
        self.assertIn("static bool BeforeKeypad(TextField __instance) => !SeedLocked(__instance);", code)

    def test_stage_hooks_draw_only_from_the_game_seed(self):
        code = self.read("src", "Campaigns", "Backend", "CampaignStageGame.cs")
        for word in ("UnityEngine.Random", "new System.Random", "new Random(", "Random.Range", "Random.value"):
            self.assertNotIn(word, code)
        self.assertIn("new DeterministicRandom(", code)

    def test_stage_hooks_act_on_the_stages_own_run(self):
        code = self.read("src", "Campaigns", "Backend", "CampaignStageGame.cs")
        # every hook but the generator's own finds its plan through Active, which compares the plan's run and stage
        for hook in ("BeforeRoomEncounter", "BeforeHallPatrol", "BeforeCivilians", "BeforeSquad", "BeforeSosig"):
            body = code[code.index("static " + ("bool" if hook in ("BeforeCivilians", "BeforeSquad") else "void") + " " + hook):]
            body = body[:body.index("\n        }\n")]
            self.assertIn("Active(out", body, hook)
        active = code[code.index("static Plan Active(out RunInfo ri)"):]
        self.assertIn("ri.Entry != plan.Run.Entry || ri.Stage != plan.Run.Stage", active[:active.index("\n        }\n")])
        # the generator's hook clears the plan for every run that is not a stage of TubeKit's with a block
        before = code[code.index("static void BeforePostGenerate"):]
        self.assertIn("active = null;\n                    return;", before)

    def test_the_game_list_stays_first(self):
        code = self.read("src", "Campaigns", "Backend", "CampaignSystem.cs")
        self.assertIn("listed.RemoveAll(a => a is FacilityCampaign fc && byAsset.ContainsKey(fc));", code)
        self.assertIn("ContentTables.Add(e.Campaign, typeof(FacilityCampaign), e.ContentId);", code)
        # loadouts, biomes, and modes resolve by reference only: no game list lists them
        for what in ("le.Asset", "e.Biome", "m, id"):
            self.assertNotRegex(code, r"ContentTables\.Add\(" + what.replace(".", r"\.") + r",")


if __name__ == "__main__":
    unittest.main()
