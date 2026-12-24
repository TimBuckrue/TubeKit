"""`tubekit.py content` and the converter pass-through:
  * the listing's file as TubeKit writes it in the game (src\\Testing\\Backend\\ContentListFile.cs, on RETUBED's .NET),
    read back by the tools, with text that needs escaping;
  * its calibers, magazine fits, and the items' round, magazine, and gun fields (ContentArms.cs, on RETUBED's .NET):
    remapped and missing references, problem notes;
  * the Markdown pages written from it: one per kind, the source of each ID, an index, the new kinds and item
    columns, and an old listing without them;
  * the command against the stand-in game: the game's arguments, the player's installed mods staged as copies,
    a listing that is not finished refused;
  * `tubekit.py verify` and the other converter commands run TubeKit's converter in isolated mode, with no PYTHONPATH.

    set TUBEKIT_RETUBED=<RETUBED folder>    (see _env.py; the .NET part is skipped without it)
    python tests\\tools\\test_content.py
"""
import json
import os
import subprocess
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _env  # noqa: E402

sys.path.insert(0, os.path.join(_env.ROOT, "tests", "testing"))
import _dotnet  # noqa: E402
import test_runner as TR  # noqa: E402

import tubekit  # noqa: E402
from tk import content as C  # noqa: E402

FAKE = os.path.join(_env.ROOT, "tests", "testing", "fake_game.py")
DRIVER = """using System;
static class ContentDriver
{
    static int Main(string[] args)
    {
        var f = new TubeKit.Backend.ContentListFile("1.0.0", "0.2.14", "v200596", "6000.3.3f1");
        f.Add("items", "extref://footlong.base/Item/Laser_Nstar", "Laser_Nstar", "game");
        f.Add("items", "extref://yourname.mymod/Item/Light", "A \\"quoted\\" light\\nwith a line break", "mod: My Mod");
        f.Add("vendo-folders", "extref://footlong.base/Folder/Tools", "Tools", "game", "");
        f.Add("", "ignored", "no kind", "game");
        f.AddType("Footlong.Content.ItemDef", 2);
        Console.WriteLine(f.Count + " " + f.Write(args[0]) + " " + System.IO.File.Exists(args[0] + ".tmp"));
        Console.WriteLine(TubeKit.Backend.ContentListFile.SourceOf("extref://footlong.base/Item/X", null));
        Console.WriteLine(TubeKit.Backend.ContentListFile.SourceOf("extref://yourname.railkit/Level/Day", null));
        return 0;
    }
}
"""

ARMS_DRIVER = """using System;
using System.Collections.Generic;
using TubeKit.Backend;
static class ArmsDriver
{
    const string G = "extref://footlong.base/";
    static int Main(string[] args)
    {
        var f = new ContentListFile("1.0.0", "0.2.14", "v200596", "6000.3.3f1");
        foreach (var n in new[] { "Round_9x19mm_FMJ_115gr", "Round_9x19mm_Old", "Round_Lost", "GPistol_9mm_17rd_Magazine",
                                  "Tube", "G17Gen3", "Laser_Nstar" })
            f.Add("items", G + n, n, "game");
        var a = new ContentArms(new Dictionary<string, string> { { G + "RoundType/9mm_old", G + "RoundType/9x19mm" } });
        a.AddCaliber(G + "RoundType/9x19mm", "9x19mm Parabellum", "game");
        a.AddCaliber(G + "RoundType/12GA", "12 Gauge", "game");
        a.AddFit(G + "RoundContainerType/GPistol", "G-Pistol", "game", "Magazine");
        a.AddFit(G + "RoundContainerType/Unused", "Unused", "game", null);
        a.AddRound(G + "Round_9x19mm_FMJ_115gr", G + "RoundType/9x19mm");
        a.AddRound(G + "Round_9x19mm_Old", G + "RoundType/9mm_old");
        a.AddRound(G + "Round_Lost", "extref://gone.mod/RoundType/Nope");
        a.AddMagazine(G + "GPistol_9mm_17rd_Magazine", G + "RoundContainerType/GPistol", new[] { G + "RoundType/9x19mm", "" }, 17, false);
        a.AddMagazine(G + "Tube", "", new[] { G + "RoundType/12GA" }, 450.5, true);
        a.AddFirearm(G + "G17Gen3", null, "ShortRecoil", new[] { G + "RoundType/9x19mm", G + "RoundType/9x19mm" },
                     new[] { G + "RoundContainerType/GPistol" });
        a.SetContainer(G + "GPistol_9mm_17rd_Magazine", "Magazine");
        a.SetContainer(G + "Tube", "Cylinder");
        a.SetContainer(G + "Laser_Nstar", "Magazine");          // not an arm: ignored
        a.SetClass(G + "G17Gen3", "SelfLoadingFirearm");
        a.SetTemplate(G + "G17Gen3", true, "ignored when true");
        a.SetTemplate(G + "Tube", false, "Tube is a Cylinder, not a magazine. Choose a box magazine as the template");
        a.SetTemplate(G + "Round_9x19mm_Old", false, null);
        a.AddRound(G + "NotListed", G + "RoundType/9x19mm");
        a.AddRound(null, G + "RoundType/9x19mm");
        a.WriteTo(f);
        Console.WriteLine(f.Write(args[0]) + " " + f.ProblemCount + " " + f.Field("items", "nope", "x", "y") + " " +
                          f.Field("items", G + "Laser_Nstar", "id", "replaced"));
        return 0;
    }
}
"""

G = "extref://footlong.base/"
# a listing with the calibers, magazine fits, and item fields (as ContentArms writes them)
ARMS = {
    "items": [
        {"id": G + "G17Gen3", "name": "G17Gen3", "source": "game", "kind": "firearm", "template": True, "class": "Handgun",
         "action": "ShortRecoil", "calibers": [G + "RoundType/9x19mm"], "fits": [G + "RoundContainerType/GPistol"]},
        {"id": G + "GPistol_9mm_17rd_Magazine", "name": "GPistol_9mm_17rd_Magazine", "source": "game",
         "kind": "magazine", "fit": G + "RoundContainerType/GPistol", "calibers": [G + "RoundType/9x19mm"], "capacity": 17,
         "container": "Magazine", "template": False, "templateWhy": "a made-up reason | with a bar"},
        {"id": G + "Laser_Nstar", "name": "Laser_Nstar", "source": "game"},
        {"id": G + "Round_9x19mm_FMJ_115gr", "name": "Round_9x19mm_FMJ_115gr", "source": "game", "kind": "round",
         "caliber": G + "RoundType/9x19mm"},
        {"id": G + "Tube", "name": "Tube", "source": "game", "kind": "magazine", "calibers": [], "capacityLength": 450.5},
    ],
    "calibers": [{"id": G + "RoundType/9x19mm", "name": "9x19mm Parabellum", "source": "game",
                  "rounds": [G + "Round_9x19mm_FMJ_115gr", "extref://my.mod/Item/Round_9mm_Hot"]}],
    "magazine-fits": [{"id": G + "RoundContainerType/GPistol", "name": "G-Pistol", "source": "game", "container": "Magazine",
                       "magazines": [G + "GPistol_9mm_17rd_Magazine"], "guns": [G + "G17Gen3"]}],
}


class PagesTest(unittest.TestCase):
    def test_pages(self):
        tmp, cleanup = _env.temp("tk_content_")
        self.addCleanup(cleanup)
        data = {"format": 1, "kind": "tubekit-content", "retubed": "0.2.14", "game": "v200596", "tubekit": "1.0.0",
                "written": "now", "complete": True,
                "kinds": {"items": [{"id": "extref://a/Item/X", "name": "X | Y", "source": "game"},
                                    {"id": "extref://m/Item/Z", "name": "Z", "source": "mod: M"}],
                          "vendo-folders": [{"id": "extref://a/F", "name": "F", "source": "game", "parent": "extref://a/Root"}],
                          "weird-kind": [{"id": "w", "name": "w", "source": "game"}]},
                "types": [{"type": "T", "count": 3}]}
        p = os.path.join(tmp, "content.json")
        with open(p, "w") as f:
            json.dump(data, f)
        pages = C.write_pages(C.read(p), tmp)
        names = [os.path.basename(x) for x in pages]
        self.assertEqual(names, ["index.md", "items.md", "vendo-folders.md", "weird-kind.md", "other-types.md"])
        with open(os.path.join(tmp, "items.md"), encoding="utf-8") as f:
            items = f.read()
        self.assertIn("| `extref://a/Item/X` | X \\| Y | game |", items)
        self.assertIn("| `extref://m/Item/Z` | Z | mod: M |", items)
        with open(os.path.join(tmp, "index.md"), encoding="utf-8") as f:
            index = f.read()
        self.assertIn("| [Items](items.md) | 2 | 1 | 1 |", index)
        self.assertIn("Do not publish them", index)
        with open(os.path.join(tmp, "vendo-folders.md"), encoding="utf-8") as f:
            self.assertIn("Parent |", f.read())
        data["complete"] = False
        with open(p, "w") as f:
            json.dump(data, f)
        with self.assertRaises(C.ContentError):
            C.read(p)

    def listing(self, kinds, **more):
        tmp, cleanup = _env.temp("tk_content_")
        self.addCleanup(cleanup)
        data = dict({"format": 1, "kind": "tubekit-content", "complete": True, "kinds": kinds, "types": []}, **more)
        p = os.path.join(tmp, "content.json")
        with open(p, "w") as f:
            json.dump(data, f)
        pages = C.write_pages(C.read(p), tmp)

        def page(name):
            with open(os.path.join(tmp, name), encoding="utf-8") as f:
                return f.read()
        return [os.path.basename(x) for x in pages], page

    def test_arms_pages(self):
        names, page = self.listing(ARMS, problems=["extref://footlong.base/Round_Lost: caliber extref://x/Nope is not "
                                                   "in the content tables"])
        self.assertEqual(names, ["index.md", "items.md", "calibers.md", "magazine-fits.md", "other-types.md"])
        cal = page("calibers.md")
        self.assertIn("| ID | Name | From | Loads |", cal)
        self.assertIn("| `extref://footlong.base/RoundType/9x19mm` | 9x19mm Parabellum | game | "
                      "`Round_9x19mm_FMJ_115gr`, `extref://my.mod/Item/Round_9mm_Hot` |", cal)
        fits = page("magazine-fits.md")
        self.assertIn("| ID | Name | From | Holds | Magazines | Guns |", fits)
        self.assertIn("| G-Pistol | game | Magazine | `GPistol_9mm_17rd_Magazine` | `G17Gen3` |", fits)
        items = page("items.md")
        self.assertIn("| ID | Name | From | Is a | Caliber or fit | Calibers | Container, capacity, class, action | Template |", items)
        self.assertIn("| G17Gen3 | game | gun | `GPistol` | `9x19mm` | Handgun, ShortRecoil | yes |", items)
        self.assertIn("| GPistol_9mm_17rd_Magazine | game | magazine | `GPistol` | `9x19mm` | Magazine, 17 rounds | "
                      "no: a made-up reason \\| with a bar |", items)
        self.assertIn("| Round_9x19mm_FMJ_115gr | game | round | `9x19mm` |  |  |  |", items)
        self.assertIn("| Tube | game | magazine |  |  | 450.5 mm of rounds |  |", items)
        self.assertIn("| Laser_Nstar | game |  |  |  |  |  |", items)
        index = page("index.md")
        self.assertIn("| [Calibers](calibers.md) | 1 | 1 | 0 |", index)
        self.assertIn("| [Magazine fits](magazine-fits.md) | 1 | 1 | 0 |", index)
        self.assertIn("## Problems", index)
        self.assertIn("- extref://footlong.base/Round_Lost: caliber", index)

    def test_old_listing(self):
        """a listing from before the calibers: no new pages, no new columns, no problems section"""
        names, page = self.listing({"items": [{"id": G + "M4A1", "name": "M4A1", "source": "game"}]})
        self.assertEqual(names, ["index.md", "items.md", "other-types.md"])
        self.assertIn("| ID | Name | From |\n| --- | --- | --- |\n| `extref://footlong.base/M4A1` | M4A1 | game |\n",
                      page("items.md"))
        self.assertNotIn("Problems", page("index.md"))

    def test_spawn_columns(self):
        """TubeKit 1.2.0: an item's size, and a Sosig profile's shown name, family, role, and spawner flag"""
        kinds = {"items": [{"id": G + "Item/Target_PopSteelPlate20cm", "name": "Target_PopSteelPlate20cm", "source": "game",
                            "bounds": [0, 0.3, 0, 0.3, 0.6, 0.2]}],
                 "sosig-profiles": [{"id": G + "SosigProfile/SProfile_Greydog_Fast", "name": "SProfile_Greydog_Fast", "source": "game",
                                     "asset": "SProfile_Greydog_Fast", "killPoints": 10, "displayName": "Greydog", "family": "Greydog",
                                     "role": "None", "spawnable": True}]}
        names, page = self.listing(kinds)
        self.assertIn("| Size (m) |", page("items.md"))
        self.assertIn("| 0.3 x 0.6 x 0.2 |", page("items.md"))
        self.assertIn("| Greydog | Greydog | yes |", page("sosig-profiles.md"))

    def test_odd_values(self):
        """fields of the wrong type are shown empty, never an error"""
        kinds = {"items": [{"id": "x", "name": "x", "source": "game", "kind": "magazine", "fit": 5, "calibers": "no",
                            "capacity": True}],
                 "calibers": [{"id": "c", "name": "c", "source": "game", "rounds": None}],
                 "magazine-fits": [{"id": "m", "name": "m", "source": "game"}]}
        names, page = self.listing(kinds, problems="not a list")
        self.assertIn("| `x` | x | game | magazine | `5` |  |  |  |", page("items.md"))
        self.assertIn("| `c` | c | game |  |", page("calibers.md"))
        self.assertIn("| `m` | m | game |  |  |  |", page("magazine-fits.md"))
        self.assertNotIn("Problems", page("index.md"))


@unittest.skipUnless(_dotnet.retubed(), "set TUBEKIT_RETUBED (its .NET runs the writer)")
class WriterTest(unittest.TestCase):
    def test_writer(self):
        tmp, cleanup = _env.temp("tk_contentw_")
        self.addCleanup(cleanup)
        src = os.path.join(tmp, "drv.cs")
        with open(src, "w") as f:
            f.write(DRIVER)
        exe = _dotnet.csc([src, os.path.join(_env.ROOT, "src", "Testing", "Backend", "ContentListFile.cs")],
                          os.path.join(tmp, "drv", "ContentDriver.dll"), self, target="exe")
        out = os.path.join(tmp, "content.json")
        lines = _dotnet.execute(exe, [out], self).splitlines()
        self.assertEqual(lines, ["3 True False", "game", "mod: yourname.railkit"])
        data = C.read(out)
        self.assertEqual(sorted(data["kinds"]), ["items", "vendo-folders"])
        self.assertEqual(data["kinds"]["items"][1]["name"], 'A "quoted" light\nwith a line break')
        self.assertEqual(data["kinds"]["vendo-folders"][0]["parent"], "")
        self.assertEqual(data["types"], [{"type": "Footlong.Content.ItemDef", "count": 2}])
        self.assertEqual(data["problems"], [])
        with open(out, encoding="utf-8") as f:
            self.assertTrue(f.read().rstrip().endswith('"complete": true\n}'))

    def test_arms(self):
        tmp, cleanup = _env.temp("tk_contenta_")
        self.addCleanup(cleanup)
        src = os.path.join(tmp, "drv.cs")
        with open(src, "w") as f:
            f.write(ARMS_DRIVER)
        backend = os.path.join(_env.ROOT, "src", "Testing", "Backend")
        # ContentArms also fills SelfTestArms' catalog (ArmsPick.cs, which reads JSON with PackageJson.cs)
        exe = _dotnet.csc([src, os.path.join(backend, "ContentListFile.cs"), os.path.join(backend, "ContentArms.cs"),
                           os.path.join(backend, "ArmsPick.cs"), os.path.join(_env.ROOT, "src", "Items", "Backend", "PackageJson.cs")],
                          os.path.join(tmp, "drv", "ArmsDriver.dll"), self, target="exe")
        out = os.path.join(tmp, "content.json")
        self.assertEqual(_dotnet.execute(exe, [out], self).splitlines(), ["True 4 False False"])
        data = C.read(out)
        self.assertEqual(sorted(data["kinds"]), ["calibers", "items", "magazine-fits"])
        items = {r["id"][len(G):]: r for r in data["kinds"]["items"]}
        cal, fit = G + "RoundType/9x19mm", G + "RoundContainerType/GPistol"
        self.assertEqual(items["Round_9x19mm_FMJ_115gr"], {"id": G + "Round_9x19mm_FMJ_115gr", "name": "Round_9x19mm_FMJ_115gr",
                                                           "source": "game", "kind": "round", "caliber": cal})
        self.assertEqual(items["Round_9x19mm_Old"]["caliber"], cal)  # remapped to the listed caliber
        self.assertEqual((items["Round_9x19mm_Old"]["template"], items["Round_9x19mm_Old"]["templateWhy"]),
                         (False, "the run time refuses it"))
        self.assertNotIn("template", items["Round_9x19mm_FMJ_115gr"])          # not known
        self.assertEqual(items["Round_Lost"]["caliber"], "extref://gone.mod/RoundType/Nope")  # as written, and noted
        mag = items["GPistol_9mm_17rd_Magazine"]
        self.assertEqual((mag["kind"], mag["fit"], mag["calibers"], mag["capacity"], mag["container"]),
                         ("magazine", fit, [cal], 17, "Magazine"))
        tube = items["Tube"]
        self.assertEqual((tube["kind"], "fit" in tube, tube["calibers"], tube["capacityLength"], "capacity" in tube, tube["container"]),
                         ("magazine", False, [G + "RoundType/12GA"], 450.5, False, "Cylinder"))
        self.assertEqual((tube["template"], tube["templateWhy"]),
                         (False, "Tube is a Cylinder, not a magazine. Choose a box magazine as the template"))
        gun = items["G17Gen3"]
        self.assertEqual(gun, {"id": G + "G17Gen3", "name": "G17Gen3", "source": "game", "kind": "firearm", "template": True,
                               "class": "SelfLoadingFirearm", "action": "ShortRecoil", "calibers": [cal], "fits": [fit]})
        self.assertEqual(items["Laser_Nstar"], {"id": G + "Laser_Nstar", "name": "Laser_Nstar", "source": "game"})
        self.assertEqual(data["kinds"]["calibers"], [
            {"id": G + "RoundType/12GA", "name": "12 Gauge", "source": "game", "rounds": []},
            {"id": cal, "name": "9x19mm Parabellum", "source": "game",
             "rounds": [G + "NotListed", G + "Round_9x19mm_FMJ_115gr", G + "Round_9x19mm_Old"]}])
        self.assertEqual(data["kinds"]["magazine-fits"], [
            {"id": fit, "name": "G-Pistol", "source": "game", "container": "Magazine",
             "magazines": [G + "GPistol_9mm_17rd_Magazine"], "guns": [G + "G17Gen3"]},
            {"id": G + "RoundContainerType/Unused", "name": "Unused", "source": "game", "magazines": [], "guns": []}])
        self.assertEqual(data["problems"], [
            G + "Round_Lost: caliber extref://gone.mod/RoundType/Nope is not in the content tables",
            G + "GPistol_9mm_17rd_Magazine: an empty caliber in its list",
            G + "Tube: names no magazine fit",
            G + "NotListed: is a round but not in the items list"])
        # the pages read it
        C.write_pages(data, tmp)


class CommandTest(unittest.TestCase):
    def setUp(self):
        self.tmp, cleanup = _env.temp("tk_contentc_")
        self.addCleanup(cleanup)
        self.r = TR.make_retubed(os.path.join(self.tmp, "RETUBED"))
        self.out = os.path.join(self.tmp, "out")

    def run_cmd(self, mode, *extra):
        os.environ["FAKE_GAME_MODE"] = mode
        return tubekit.main(["content", "--retubed", self.r.root, "--out", self.out, "--window", "normal",
                             "--tubekit", os.path.join(self.r.plugins, "H3VR2-TubeKit", "TubeKit.dll"),
                             "--fake-game", FAKE] + list(extra))

    def test_listing(self):
        self.assertEqual(self.run_cmd("list"), 0)
        for n in ("content.json", "index.md", "items.md", "vendo-folders.md", "sound-classes.md", "calibers.md",
                  "other-types.md"):
            self.assertTrue(os.path.isfile(os.path.join(self.out, n)), n)
        with open(os.path.join(self.out, "fake_args.json")) as f:
            args = json.load(f)
        self.assertEqual(os.path.normcase(args[args.index("-tubekit-content-list") + 1]), os.path.normcase(self.out))
        self.assertNotIn("-tubekit-selftest", args)
        # the player's installed mods go in as copies, TubeKit once
        plugins = os.path.join(self.out, "_stage", "BepInEx", "plugins")
        self.assertTrue(os.path.isfile(os.path.join(plugins, "SomeoneElse", "Other.dll")))
        self.assertTrue(os.path.isfile(os.path.join(plugins, "H3VR2-TubeKit", "TubeKit.dll")))

    def test_prefabs_switch(self):
        """the prefab pass is on by default, and --no-prefabs turns it off in the game"""
        self.assertEqual(self.run_cmd("list"), 0)
        with open(os.path.join(self.out, "fake_args.json")) as f:
            self.assertNotIn("-tubekit-content-no-prefabs", json.load(f))
        self.assertEqual(self.run_cmd("list", "--no-prefabs"), 0)
        with open(os.path.join(self.out, "fake_args.json")) as f:
            args = json.load(f)
        self.assertEqual(args[args.index("-tubekit-content-list") + 2], "-tubekit-content-no-prefabs")

    def test_sounds_switch(self):
        """--sounds starts the game with sound and asks the listing for the sounds, and the sounds page is written"""
        from tk import runner
        self.assertEqual(self.run_cmd("list"), 0)
        with open(os.path.join(self.out, "fake_args.json")) as f:
            self.assertNotIn("-tubekit-content-sounds", json.load(f))
        self.assertFalse(os.path.isfile(os.path.join(self.out, "sounds.md")))
        self.assertEqual(self.run_cmd("list", "--sounds", "--no-prefabs"), 0)
        with open(os.path.join(self.out, "fake_args.json")) as f:
            args = json.load(f)
        self.assertIn("-tubekit-content-sounds", args)
        self.assertIn("-tubekit-content-no-prefabs", args)
        self.assertTrue(os.path.isfile(os.path.join(self.out, "sounds.md")))
        # with the real game, sound on reaches its start: gamestart.py gets --sound, and without it does not
        loud = runner.command(runner.Options(retubed=self.r, sound=True), ["x"])
        quiet = runner.command(runner.Options(retubed=self.r, sound=False), ["x"])
        self.assertIn("--sound", loud[:loud.index("--")])
        self.assertNotIn("--sound", quiet[:quiet.index("--")])

    def test_sounds_from_an_older_tubekit(self):
        """a TubeKit that lists no sounds when asked: one clear line and exit 1, not a silent missing page"""
        self.assertEqual(self.run_cmd("list-no-sounds", "--sounds"), 1)
        self.assertFalse(os.path.isfile(os.path.join(self.out, "sounds.md")))

    def test_given_tubekit_wins_over_the_installed_one(self):
        """--tubekit with the installed mods: the TubeKit named runs, and the installed copy is left out of the stage"""
        other = os.path.join(self.tmp, "newer", "TubeKit.dll")
        os.makedirs(os.path.dirname(other))
        with open(other, "wb") as f:
            f.write(b"a TubeKit.dll other than the installed one")
        os.environ["FAKE_GAME_MODE"] = "list"
        code = tubekit.main(["content", "--retubed", self.r.root, "--out", self.out, "--window", "normal",
                             "--tubekit", other, "--fake-game", FAKE])
        self.assertEqual(code, 0)
        plugins = os.path.join(self.out, "_stage", "BepInEx", "plugins")
        staged = [os.path.join(d, f) for d, _, fs in os.walk(plugins) for f in fs if f == "TubeKit.dll"]
        self.assertEqual(len(staged), 1, staged)
        with open(staged[0], "rb") as f:
            self.assertEqual(f.read(), b"a TubeKit.dll other than the installed one")
        self.assertTrue(os.path.isfile(os.path.join(plugins, "SomeoneElse", "Other.dll")))

    def test_without_mods(self):
        self.assertEqual(self.run_cmd("list", "--no-mods"), 0)
        self.assertFalse(os.path.exists(os.path.join(self.out, "_stage", "BepInEx", "plugins", "SomeoneElse")))

    def test_unfinished(self):
        self.assertEqual(self.run_cmd("list-cut"), 1)
        self.assertFalse(os.path.exists(os.path.join(self.out, "index.md")))

    def test_default_out_is_outside_the_repository(self):
        out = C.default_out(self.r)
        self.assertTrue(out.endswith(os.path.join("TubeKit", "content", "0.2.14_v200596")), out)
        self.assertFalse(os.path.normcase(out).startswith(os.path.normcase(_env.ROOT)))


class ConverterPassThrough(unittest.TestCase):
    def test_verify_runs_isolated(self):
        tmp, cleanup = _env.temp("tk_conv_")
        self.addCleanup(cleanup)
        # a module named like one tubekit_py imports, in the current folder: isolated mode never picks it up
        with open(os.path.join(tmp, "json.py"), "w") as f:
            f.write("raise SystemExit('the planted module ran')\n")
        # started as tools.cmd starts it (-E -s); the converter's own process must not take the current folder's module
        env = dict(os.environ, PYTHONPATH=tmp)
        p = subprocess.run([sys.executable, "-E", "-s", os.path.join(_env.ROOT, "tools", "tubekit.py"), "verify",
                            os.path.join(tmp, "no such folder")], capture_output=True, encoding="utf-8",
                           errors="replace", cwd=tmp, env=env)
        self.assertNotIn("planted", p.stdout + p.stderr)
        self.assertIn("is not a folder", p.stdout + p.stderr)
        h = subprocess.run([sys.executable, os.path.join(_env.ROOT, "tools", "tubekit.py"), "--help"],
                           capture_output=True, encoding="utf-8", errors="replace")
        for name in ("verify", "convert", "inspect", "find-h3vr", "content"):
            self.assertIn(name, h.stdout)


if __name__ == "__main__":
    unittest.main()
