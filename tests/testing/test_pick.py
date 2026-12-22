"""The picking rules of SelfTestArms.MagazineFor, RoundFor, GunFor, HasMode, Capacity, and BaseVelocity
(src\\Testing\\Backend\\ArmsPick.cs), on RETUBED's .NET, with a made-up content listing (tests\\testing\\PickDriver.cs):
the package's own items first, then the game's, the capacity a gun is listed with, no clips, no blanks, only self-loading
guns, a caliber and a fit of a mod's own, a converted package with no gun, and a reason for every miss. Reading the
game's items needs the game: the generated test of TubeKit for Unity runs it.

    set TUBEKIT_RETUBED=<a RETUBED folder set up once>
    python tests\\testing\\test_pick.py
"""
import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _dotnet  # noqa: E402

SOURCES = ["src/Testing/Backend/ArmsPick.cs", "src/Items/Backend/PackageJson.cs"]

G = "extref://footlong.base/"


@unittest.skipUnless(_dotnet.retubed(), "set TUBEKIT_RETUBED to a RETUBED folder (its .NET runs the driver)")
class PickTest(unittest.TestCase):
    out = None

    def lines(self):
        if PickTest.out is None:
            text = _dotnet.run(os.path.join(_dotnet.HERE, "PickDriver.cs"), SOURCES, [], self)
            PickTest.out = dict(ln.split(" ", 1) for ln in text.splitlines() if " " in ln)
        return PickTest.out

    def test_read(self):
        o = self.lines()
        self.assertEqual(o["count"], "36")       # the crate is not a round, a magazine, or a gun
        self.assertEqual(o["find"], "G17Gen3,Hot9,OwnMag,none: Nope is not a round, a magazine, or a gun of the game's item list")
        self.assertTrue(o["find-not-arm"].startswith("none: Crate"))

    def test_magazines(self):
        o = self.lines()
        self.assertEqual(o["mag-g17"], "GMag_17rd")               # the listed capacity, not the shorter 10 or the clip
        self.assertEqual(o["mag-g17-own"], "Mag33")               # the package's own first
        self.assertEqual(o["mag-m4"], "Mag_PM_30rd")              # 30 as listed, the plainest of the two
        self.assertEqual(o["mag-own-pistol"], "OwnMag")
        self.assertEqual(o["mag-own-pistol-game"], "OwnMag")      # the only one of its fit, even unasked
        self.assertEqual(o["mag-for-round"], "GMag_17rd")
        self.assertEqual(o["mag-not-gun"], f"none: {G}GMag_17rd is not a gun")
        self.assertEqual(o["mag-wrong-round"], f"none: {G}M4A1 does not chamber {G}Round_9_FMJ")

    def test_rounds(self):
        o = self.lines()
        self.assertEqual(o["round-g17"], "Round_9_FMJ")           # the gun's default round, never the blank
        self.assertEqual(o["round-g17-own"], "Hot9")
        self.assertEqual(o["round-g17long"], "Round_9_JHP")       # no default of its own: its magazine's
        self.assertEqual(o["round-mag"], "Round_9_FMJ")           # the plainest, the game's before a mod's
        self.assertEqual(o["round-own"], "OwnRound")
        self.assertEqual(o["round-own-none"], "OwnRound")
        self.assertEqual(o["round-of-round"], f"none: {G}Round_556 is not a gun or a magazine")
        self.assertEqual(o["round-loose"], "Round_9_FMJ")         # a gun that takes no magazine: a round it chambers
        # a revolver's only fit is its speedloader's, a bolt action's its stripper clip's: no box magazine, so loose
        # rounds it chambers, the plainest first, the package's own before them
        self.assertEqual(o["round-speedloader"], "Round_357Magnum_JSP")
        self.assertEqual(o["round-clip"], "Round_762R")
        self.assertEqual(o["round-speedloader-own"], "Round_38Special_LRN")
        self.assertEqual(o["mag-speedloader"], f"none: the fits {G}Wheel357 takes ({G}RC_Speedloader_357) hold only clips, "
                                               "cylinders, or speedloaders, no box magazine")
        self.assertEqual(o["mag-clip"], f"none: the fits {G}ClipBolt takes ({G}RC_StripperClip_762R) hold only clips, "
                                        "cylinders, or speedloaders, no box magazine")

    def test_guns(self):
        o = self.lines()
        self.assertEqual(o["gun-mag33"], "G17Gen3")
        self.assertEqual(o["gun-mag30"], "M4A1")                  # the bolt action is left out
        self.assertEqual(o["gun-hot9"], "G17Gen3")
        self.assertEqual(o["gun-fmj"], "G17Gen3")                 # its default round first
        self.assertEqual(o["gun-own-round"], "OwnPistol")
        self.assertEqual(o["gun-own-mag"], "OwnPistol")
        self.assertEqual(o["gun-tube"], f"none: no gun of the game or the package takes {G}Tube (fit {G}RC_Tube)")
        self.assertEqual(o["gun-of-gun"], f"none: {G}M4A1 is not a magazine or a round")

    def test_package_with_no_gun(self):
        """a converted package of rounds and a magazine and no gun: the game's guns fire them"""
        o, v = self.lines(), "extref://yourname.conv/Item/"
        # a mod round of a game caliber: a game gun read with no class and no action tag (self-loading by its modes, the
        # pump action of the same caliber left out), and a game magazine when the package has none that holds it
        self.assertEqual(o["conv-round-gun"], "AKM")
        self.assertEqual(o["conv-round-mag-game"], "AKMag_30")
        self.assertEqual(o["conv-round-mag"], "AKMag40")         # the package's own magazine first when it has one
        # a mod magazine of a game fit: a game gun, and the package's round
        self.assertEqual(o["conv-mag-gun"], "AKM")
        self.assertEqual(o["conv-mag-round"], "Hot762")
        # a round of a caliber of the mod's own, and no gun for it in the package
        self.assertEqual(o["conv-own-round"], f"none: the package has no gun for the caliber extref://yourname.conv/Caliber/Long "
                                              f"of {v}LongRound, a caliber of a mod's own")
        # a round whose caliber was not read: a reason, then its template's caliber finds the gun
        self.assertEqual(o["conv-unread"], f"none: {v}Unread762 names no caliber the game's item list could read")
        self.assertEqual(o["conv-unread-template"], "AKM")

    def test_modes_capacity_velocity(self):
        o = self.lines()
        self.assertEqual(o["modes"], "True,False,True,True")
        self.assertEqual(o["mode-safe"], "False the game's item definitions do not say whether a gun has a safety")
        self.assertEqual(o["capacity"], "33,17")
        self.assertEqual(o["capacity-tube"], f"-1 {G}Tube lists no capacity in rounds")
        self.assertEqual(o["velocity"], "396,360")
        self.assertEqual(o["velocity-none"], f"0 {G}Round_9_JHP lists no base velocity")

    def test_no_semicolons_in_reasons(self):
        for k, v in self.lines().items():
            self.assertNotIn(";", v, k)


if __name__ == "__main__":
    unittest.main()
