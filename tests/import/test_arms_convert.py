"""The converter's rounds, magazines, and guns (tubekit_py.arms): recognizing them
in made-up first-game prefabs, the tables, the template, caliber, and fit chosen for each, the items written, the
choices file kept between runs, and the package passing the format's reference validator. The made-up prefabs are fed
to the layers above the file reader (tests\\import\\_support.py). Nothing here comes from a real mod."""
import json
import math
import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _support  # noqa: E402
from _support import pptr  # noqa: E402

from tubekit_py import arms as A  # noqa: E402
from tubekit_py import itempkg  # noqa: E402
from tubekit_py import items as I  # noqa: E402
from tubekit_py import recipe as R  # noqa: E402
from tubekit_py import tables as T  # noqa: E402
from tubekit_py.convert import Converter  # noqa: E402
from tubekit_py.unity import level as L  # noqa: E402
from tubekit_py.unity import math as umath  # noqa: E402

CUBE = pptr(10202, 1)        # Unity's built-in cube: a primitive in the package


def box(b, g):
    b.comp(g, "MeshFilter", {"m_Mesh": CUBE})
    b.comp(g, "MeshRenderer", {"m_Enabled": 1, "m_Materials": []})


def collider(b, g, size=(0.02, 0.02, 0.1)):
    b.comp(g, "BoxCollider", {"m_Enabled": 1, "m_IsTrigger": 0, "m_Center": {"x": 0, "y": 0, "z": 0},
                              "m_Size": dict(zip("xyz", size))})


def rx(deg):
    h = math.radians(deg) / 2
    return (math.sin(h), 0.0, 0.0, math.cos(h))


def pistol(b, family=39, cls="Handgun", hold_rot=rx(-60), hammer=True, eject=None, hold_pos=(0, 0.02, -0.03), audio=0, fields=None):
    fired_by_hammer = hammer
    """a made-up first-game handgun: a frame, a slide with its stops, a trigger, a hammer and a safety (or, with
    hammer False, a striker-fired gun with neither), a slide catch, a magazine release, a chamber, a muzzle, a hold
    point, a fore grip, an under rail, and a muzzle mount"""
    root = b.go("Pistol", asset="assets/pistol.prefab")
    b.comp(root, "Rigidbody", {"m_Mass": 0.85, "m_Drag": 0, "m_AngularDrag": 0.05, "m_UseGravity": 1})
    frame = b.go("Frame", parent=root)
    box(b, frame)
    collider(b, frame)
    slide = b.go("_Slide", parent=root, pos=(0, 0.03, 0.0))
    box(b, b.go("SlideMesh", parent=slide))
    fwd = b.go("Point_Slide_Forward", parent=root, pos=(0, 0.03, 0.0))
    rear = b.go("Point_Slide_Rear", parent=root, pos=(0, 0.03, -0.05))
    sc = b.script(slide, "HandgunSlide", {"Point_Slide_Forward": pptr(fwd), "Point_Slide_Rear": pptr(rear)})
    trigger, hammer, safety = b.go("Trigger", parent=frame), b.go("Hammer", parent=frame), b.go("Safety", parent=frame)
    catch, release = b.go("Catch", parent=frame), b.go("Release", parent=frame)
    for g in (trigger, hammer, safety, catch, release):
        box(b, g)
    chamber = b.go("_Chamber", parent=root, pos=(0, 0.03, 0.05), rot=(0, 0, -0.7071068, 0.7071068))
    cc = b.script(chamber, "FVRFireArmChamber", {"RoundType": 18})
    muzzle = b.go("Point_Muzzle", parent=root, pos=(0, 0.03, 0.16))
    magpos = b.go("Point_Mag_MountPos", parent=root, pos=(0, -0.03, -0.01))
    hold = b.go("PoseOverride", parent=root, pos=hold_pos, rot=hold_rot)
    fg = b.go("_ForeGrip", parent=root, pos=(0, 0.02, 0.15))
    fgp = b.go("PoseOverride", parent=fg, pos=(0, 0.01, 0.0))
    b.script(fg, "FVRAlternateGrip", {"PoseOverride": pptr(fgp), "PrimaryObject": pptr(root)})
    under = b.go("_UnderMount", parent=root, pos=(0, -0.01, 0.08))
    pf, pr = b.go("Point", parent=under, pos=(0, 0, 0.02)), b.go("Point", parent=under, pos=(0, 0, -0.02))
    um = b.script(under, "FVRFireArmAttachmentMount", {"Type": 0, "Point_Front": pptr(pf), "Point_Rear": pptr(pr)})
    sup = b.go("_SuppressorMount", parent=root, pos=(0, 0.03, 0.16))
    sm = b.script(sup, "FVRFireArmAttachmentMount", {"Type": 2, "Point_Front": pptr(sup), "Point_Rear": pptr(sup)})
    extra = {}
    if eject is not None:
        extra["MagazineEjectPos"] = pptr(b.go("Point_Mag_EjectPos", parent=root, pos=eject))
        extra["ReloadTriggerWell"] = pptr(b.go("ReloadWell", parent=root, pos=(0, -0.04, -0.015), rot=rx(15)))
    b.script(root, cls, {"ObjectWrapper": pptr(0), "SpawnLockable": 1, "AudioClipSet": pptr(audio), "RecoilProfile": pptr(0),
                         "RoundType": 18, "MagazineType": family, "MuzzlePos": pptr(muzzle), "MagazineMountPos": pptr(magpos),
                         "PoseOverride": pptr(hold), "Foregrip": pptr(fg), "Slide": pptr(sc), "Chamber": pptr(cc),
                         "Trigger": pptr(trigger), "Hammer": pptr(hammer), "Safety": pptr(safety),
                         "SlideRelease": pptr(catch), "MagazineReleaseButton": pptr(release), "HasSafety": int(fired_by_hammer),
                         "HasHammer": int(fired_by_hammer), "HasSlideRelease": 1, "HasMagReleaseButton": 1, "FireSelectorModes": [{"ModeType": 1}],
                         "AttachmentMounts": [pptr(um), pptr(sm)], **extra, **(fields or {})})
    return root


def magazine(b, family=4100, capacity=21):
    root = b.go("Mag", asset="assets/mag.prefab")
    b.comp(root, "Rigidbody", {"m_Mass": 0.1, "m_Drag": 0, "m_AngularDrag": 0.05, "m_UseGravity": 1})
    body = b.go("Body", parent=root)
    box(b, body)
    collider(b, body, (0.02, 0.1, 0.03))
    fol = b.go("Follower", parent=root, pos=(0, 0.05, 0))
    box(b, fol)
    shown = [b.go("Round", parent=root, pos=(0, 0.055 - 0.005 * k, 0.01)) for k in range(3)]
    for g in shown:
        box(b, g)
    b.script(root, "FVRFireArmMagazine", {"ObjectWrapper": pptr(0), "SpawnLockable": 1, "MagazineType": family,
                                          "RoundType": 18, "m_capacity": capacity, "UsesFollower": 1, "Follower": pptr(fol),
                                          "DisplayBullets": [pptr(g) for g in shown]})
    return root


def cartridge(b, number=9001):
    root = b.go("Cartridge", asset="assets/cartridge.prefab")
    b.comp(root, "Rigidbody", {"m_Mass": 0.05, "m_Drag": 0, "m_AngularDrag": 0.05, "m_UseGravity": 1})
    live = b.go("Live", parent=root, pos=(0, 0, 0.005))
    lr = b.comp(live, "MeshFilter", {"m_Mesh": CUBE})
    lr = b.comp(live, "MeshRenderer", {"m_Enabled": 1, "m_Materials": []})
    spent = b.go("Spent", parent=root, pos=(0, 0, 0.005))
    b.comp(spent, "MeshFilter", {"m_Mesh": CUBE})
    sr = b.comp(spent, "MeshRenderer", {"m_Enabled": 1, "m_Materials": []})
    proj = b.go("Bullet", asset="assets/bullet.prefab")
    b.script(proj, "BallisticProjectile", {"Mass": 0.0081, "Dimensions": {"x": 0.0066, "y": 0.0066, "z": 0.025},
                                           "MuzzleVelocityBase": 790.0})
    b.script(root, "FVRFireArmRound", {"ObjectWrapper": pptr(0), "SpawnLockable": 1, "RoundType": number, "RoundClass": 7530,
                                       "UnfiredRenderer": pptr(lr), "FiredRenderer": pptr(sr),
                                       "BallisticProjectilePrefab": pptr(proj), "NumProjectiles": 1, "ProjectileSpread": 0.0})
    return root, live, spent


def bounds_patch(test, table):
    """made-up meshes have no vertices: the round's measured bounds come from table (game object -> bounds)"""
    old = A._subtree_bounds
    A._subtree_bounds = lambda lv, cache, g, root: table.get(g)
    test.addCleanup(setattr, A, "_subtree_bounds", old)


def converter(test, choices=None, items=None):
    d = _support.tmpdir(test)
    doc = {"format": "tubekit.recipe", "version": 1, "name": "t", "sources": [{"id": "s", "files": ["x"], "own": True}],
           "items": items or [{"source": "s", "prefab": "Pistol"}]}
    if choices:
        doc["choices"] = choices
    rc = R.parse(doc, d, "t.json")
    return Converter(rc, os.path.join(d, "out"), log=lambda *_: None), d


def clean(it):
    for k in ("_first", "_related", "_notes"):
        it.pop(k, None)
    return it


class TablesTest(unittest.TestCase):
    def test_tables_hold_ids_that_agree(self):
        ids = [g["id"] for g in T.GUN_TEMPLATES]
        self.assertEqual(len(ids), len(set(ids)))
        fits = {r[0] for r in T.FIT_MAGAZINES}
        for g in T.GUN_TEMPLATES:
            self.assertIn(g["family"], T.AUTO_FAMILIES + ("other",) + tuple(T.MANUAL_FAMILIES))
            if g["family"] in T.AUTO_FAMILIES or g["fit"]:
                self.assertIn(g["fit"], fits, g["id"])
        # every first-game class that converts names a family the tables have a template of
        for cls, (fam, words) in T.FIRST_GUN_CLASSES.items():
            self.assertTrue(fam in ("closedbolt",) or any(g["family"] == fam for g in T.GUN_TEMPLATES), cls)
            self.assertNotIn(cls, T.ACTIONS_NOT_CONVERTED)
            self.assertTrue(set(g["lacks"]) <= set(itempkg.PART_ROLES), g["id"])
        for n, (name, cal) in T.FIRST_CALIBERS.items():
            self.assertTrue(cal is None or cal.startswith("RoundType_"), n)
        for cal, rid in T.ROUND_TEMPLATES.items():
            self.assertTrue(rid.startswith("Round_"), cal)
        for n, (name, fit) in T.FIRST_MAGAZINES.items():
            self.assertIn(fit, fits, name)
        for k, v in T.GRIP_FROM_FIRST_GAME.items():
            self.assertAlmostEqual(sum(x * x for x in v["rot"]), 1.0, places=3)

    def test_nearest_caliber(self):
        # a 6.5 mm bullet in a 38 mm case with an 11 mm head: the game has the caliber, but no round of it
        self.assertEqual(T.nearest_caliber(6.6, 38.5, 11.1)[0], "RoundType_6_5mmGrendel")
        self.assertEqual(T.nearest_caliber(6.6, 38.5, 11.1, with_rounds=True)[0], "RoundType_762x39mm")
        self.assertEqual(T.nearest_caliber(9.0, 19.0, 9.9)[0], "RoundType_9x19mmParabellum")
        self.assertEqual(T.nearest_caliber(None, 19.0), (None, None))

    def test_magazine_for_fit(self):
        self.assertEqual(T.magazine_for_fit("RC_Magazine_STANAGM16", 28), "Magazine_PM_30rd")
        self.assertEqual(T.magazine_for_fit("RC_Magazine_GPistol_9mm_FullSize", 33), "GPistol_9mm_17rd_Magazine")
        self.assertIsNone(T.magazine_for_fit("RC_Nothing", 10))


class GunTest(unittest.TestCase):
    def test_a_handgun_on_its_template(self):
        cv, _ = converter(self)
        b = _support.Prefabs()
        root = pistol(b, hammer=False)
        lv = L.Level(b.finish())
        it, why = cv.item(lv, root, {"source": "s", "prefab": "Pistol"})
        self.assertIsNone(why)
        notes = "\n".join(it["_notes"])
        clean(it)
        self.assertEqual(it["kind"], "firearm_from_template")
        self.assertEqual(it["mass"], 0.85)
        for k in ("drag", "angularDrag", "gravity", "kinematic", "grab", "recoilMass", "toggles", "attachment"):
            self.assertNotIn(k, it)
        f = it["firearm"]
        self.assertEqual(f["template"], "G17Gen3")
        roles = {p["role"]: p["node"] for p in f["parts"]}
        self.assertEqual(roles, {"slide": "_Slide", "trigger": "Trigger", "slideStop": "Catch", "magazineCatch": "Release"})
        # every part but the slide turns about its own node's origin, the first game's pivot
        self.assertEqual({p["role"]: p.get("pivot", False) for p in f["parts"]},
                         {"slide": False, "trigger": True, "slideStop": True, "magazineCatch": True})
        self.assertIn("turning about your own pivots (pivot): trigger, slideStop, magazineCatch", notes)
        self.assertIn("template G17Gen3: chosen by a part for each of its parts (magazineCatch, slideStop, trigger)", notes)
        self.assertEqual(f["slideTravel"], 0.05)
        self.assertEqual(f["colliders"], "nodes")
        self.assertNotIn("calibers", f)          # 9x19 and the G-pistol fit are the template's
        self.assertNotIn("fits", f)
        pts = f["points"]
        nodes = {n["name"]: n for n in it["nodes"]}
        self.assertEqual(pts["muzzle"], "Point_Muzzle")
        # the case head of a chambered round: the first game's chamber (0, 0.03, 0.05) is the round's middle, so half a
        # 9x19 round (1.55 times its 19.2 mm case, without the round's sheet) back along the bore
        self.assertEqual(nodes[pts["action"]]["pos"], [0.0, 0.03, round(0.05 - 0.0192 * 1.55 / 2, 5)])
        self.assertNotIn("rot", nodes[pts["action"]])       # only the chamber's place: the template's chamber keeps its turn
        self.assertEqual(nodes[pts["well"]]["pos"], [0.0, -0.03, -0.01])   # where the first game seats the magazine
        self.assertEqual(pts["foreGrip"], pts["mainGrip"])  # a handgun's support hand holds at the main grip
        self.assertEqual(pts["rail:_RailMount"], "Rail_RailMount")
        self.assertEqual(nodes["Rail_RailMount"]["pos"], [0.0, -0.01, 0.08])
        self.assertNotIn("stock", pts)
        # the main grip: the hold point moved by the fixed step of GRIP_FROM_FIRST_GAME, in the hold point's frame, and
        # turned as the game's handguns hold (22 degrees down from the bore) without the template's sheet
        c = T.GRIP_FROM_FIRST_GAME["handgun"]
        m = umath.mul(umath.trs((0, 0.02, -0.03), rx(-60), (1, 1, 1)), umath.trs(c["pos"], c["rot"], (1, 1, 1)))
        p, q, _ = umath.decompose(m)
        g = nodes[pts["mainGrip"]]
        for a, b2 in zip(g["pos"], p):
            self.assertAlmostEqual(a, b2, places=4)
        for a, b2 in zip(g["rot"], rx(T.HANDGUN_GRIP_TURN)):
            self.assertAlmostEqual(a, b2, places=4)
        self.assertIn("the grip's turn: 22.0 degrees down from the bore, as the game's handguns hold. The template's "
                      "sheet gives its own. The first game's hold point gave 25.5", notes)
        self.assertIn("check in the game: held at its grip", notes)
        self.assertIn("dropped: its recoil profile", notes)
        self.assertNotIn("_SuppressorMount", notes)           # the muzzle point moves the template's muzzle mount

    def test_a_hammer_gun_takes_a_template_with_a_hammer(self):
        cv, _ = converter(self)
        b = _support.Prefabs()
        root = pistol(b)
        it, _ = cv.item(L.Level(b.finish()), root, {"source": "s", "prefab": "Pistol"})
        f = it["firearm"]
        self.assertEqual(f["template"], "M1911A1")               # a part for every part, before the caliber
        self.assertEqual({p["role"] for p in f["parts"]},
                         {"slide", "trigger", "hammer", "safety", "slideStop", "magazineCatch"})
        self.assertEqual(f["calibers"], ["RoundType_9x19mmParabellum"])
        # no magazine of its family in the package: the gun takes the game's fit of its family
        self.assertEqual(f["fits"], ["RC_Magazine_GPistol_9mm_FullSize"])
        # a .45 template sounds like a .45: the shot sound of a 9 mm handgun of the same size
        self.assertEqual(f["shotSoundFrom"], "G17Gen3")
        self.assertIn("sound: the shot sound of G17Gen3", "\n".join(it["_notes"]))

    def test_the_hold_point_can_be_copied(self):
        cv, _ = converter(self, items=[{"source": "s", "prefab": "Pistol", "mainGrip": "copied", "template": "M1911A1"}])
        b = _support.Prefabs()
        root = pistol(b)
        lv = L.Level(b.finish())
        it, _ = cv.item(lv, root, {"source": "s", "prefab": "Pistol", "mainGrip": "copied", "template": "M1911A1"})
        f = it["firearm"]
        self.assertEqual(f["template"], "M1911A1")
        self.assertIn("hammer", {p["role"] for p in f["parts"]})      # the 1911 has a hammer and a thumb safety
        self.assertIn("safety", {p["role"] for p in f["parts"]})
        self.assertEqual(f["calibers"], ["RoundType_9x19mmParabellum"])  # not the template's .45
        self.assertEqual(f["fits"], ["RC_Magazine_GPistol_9mm_FullSize"])
        g = next(n for n in it["nodes"] if n["name"] == f["points"]["mainGrip"])
        self.assertEqual(g["pos"], [0.0, 0.02, -0.03])
        self.assertIn("your choice", "\n".join(it["_notes"]))

    def grip_of(self, cls="Handgun", hold_pos=(0, 0.045, 0.06), eject=None, spec=None):
        spec = spec or {"source": "s", "prefab": "Pistol"}
        cv, _ = converter(self, items=[spec])
        b = _support.Prefabs()
        root = pistol(b, cls=cls, hammer=False, hold_rot=rx(-57), hold_pos=hold_pos, eject=eject)
        it, why = cv.item(L.Level(b.finish()), root, spec)
        self.assertIsNone(why)
        nodes = {n["name"]: n for n in it["nodes"]}
        step = umath.mul(umath.trs(hold_pos, rx(-57), (1, 1, 1)),
                         umath.trs(T.GRIP_FROM_FIRST_GAME["handgun" if cls == "Handgun" else "long"]["pos"],
                                   T.GRIP_FROM_FIRST_GAME["handgun" if cls == "Handgun" else "long"]["rot"], (1, 1, 1)))
        p, q, _ = umath.decompose(step)
        return nodes[it["firearm"]["points"]["mainGrip"]], p, q, "\n".join(it["_notes"])

    def test_a_hold_point_ahead_of_the_magazine_puts_the_hand_on_the_magazines_line(self):
        # a made-up hold point above and ahead of the chamber: the step would put the hand under the barrel, 80 mm ahead
        # of the magazine. The hand goes on the magazine's line (the mount's up here) 70.1 mm under the case head
        # (0, 0.03, 0.0351) and 3.8 mm ahead, turned as the game's handguns hold without the template's sheet
        g, p, q, notes = self.grip_of()
        self.assertGreater(p[2], 0.05)
        head_y = 0.03
        for a, b2 in zip(g["pos"], (0.0, head_y - T.GRIP_ON_MAGAZINE["below"], -0.01 + T.GRIP_ON_MAGAZINE["ahead"])):
            self.assertAlmostEqual(a, b2, places=4)
        for a, b2 in zip(g["rot"], rx(T.HANDGUN_GRIP_TURN)):
            self.assertAlmostEqual(a, b2, places=4)
        self.assertIn("the grip: the first game's hold point puts the hand 39 mm ahead of the chambered round's case "
                      "head, 80 mm ahead of the magazine, where no hand holds a handgun. The hand is placed on the "
                      "magazine's line instead, 70 mm under the case head and 41 mm behind it\n", notes)
        self.assertIn("The grip point is on the magazine's line under the chamber, since the hold point put the hand "
                      "ahead of the magazine. It turns 22 degrees down from the bore, as the game's handguns hold", notes)

    def test_a_handguns_grip_turns_as_its_templates_sheet_has_it(self):
        cv, d = converter(self)
        cv.sheets = os.path.join(d, "sheets")
        made_up_sheets(cv.sheets)
        p = os.path.join(cv.sheets, "G17Gen3.template.json")
        with open(p, encoding="utf-8") as fh:
            sh = json.load(fh)
        sh["points"]["mainGrip"]["rot"] = list(rx(24))
        with open(p, "w", encoding="utf-8") as fh:
            json.dump(sh, fh)
        cv.arms = A.Plan(cv)
        b = _support.Prefabs()
        root = pistol(b, hammer=False)
        it, _ = cv.item(L.Level(b.finish()), root, {"source": "s", "prefab": "Pistol"})
        g = next(n for n in it["nodes"] if n["name"] == it["firearm"]["points"]["mainGrip"])
        for a, b2 in zip(g["rot"], rx(24)):
            self.assertAlmostEqual(a, b2, places=5)
        self.assertIn("the grip's turn: 24.0 degrees down from the bore, as the template's sheet has it, so the gun points "
                      "as the template does in the hand. The first game's hold point gave 25.5", "\n".join(it["_notes"]))
        self.assertIn("It turns as the template's grip does, so the gun points as the template does in the hand",
                      "\n".join(it["_notes"]))

    def test_the_magazines_line_follows_the_eject_point(self):
        # an eject point 100 mm down a line leaning 15 degrees: the hand follows that line down from the mount
        eject = (0.0, -0.03 - 0.1 * math.cos(math.radians(15)), -0.01 - 0.1 * math.sin(math.radians(15)))
        g, _, _, _ = self.grip_of(eject=eject)
        drop = 0.03 - T.GRIP_ON_MAGAZINE["below"] + 0.03
        want = (0.0, 0.03 - T.GRIP_ON_MAGAZINE["below"],
                -0.01 + drop * math.tan(math.radians(15)) + T.GRIP_ON_MAGAZINE["ahead"])
        for a, b2 in zip(g["pos"], want):
            self.assertAlmostEqual(a, b2, places=4)

    def test_a_hold_point_behind_the_magazine_and_a_long_gun_keep_the_step(self):
        # a hand behind its magazine is a gun whose magazine sits ahead of its grip: the hold point is kept
        for cls, hold in (("Handgun", (0, 0.02, -0.09)), ("ClosedBoltWeapon", (0, 0.045, 0.06))):
            with self.subTest(cls):
                g, p, q, notes = self.grip_of(cls=cls, hold_pos=hold)
                for a, b2 in zip(g["pos"], p):
                    self.assertAlmostEqual(a, b2, places=4)
                # a long gun keeps the step's turn: the game's long guns hold from 28 to 45 degrees
                for a, b2 in zip(g["rot"], q if cls != "Handgun" else rx(T.HANDGUN_GRIP_TURN)):
                    self.assertAlmostEqual(a, b2, places=4)
                self.assertNotIn("the grip: the first game's hold point puts the hand", notes)
                self.assertIn("The grip point is the first game's hold point moved by a fixed step", notes)

    def test_a_copied_hold_point_is_kept_where_it_is(self):
        spec = {"source": "s", "prefab": "Pistol", "mainGrip": "copied"}
        g, _, _, notes = self.grip_of(spec=spec)
        self.assertEqual(g["pos"], [0.0, 0.045, 0.06])
        self.assertIn("The grip point is the first game's hold point as it is", notes)

    def test_a_lever_action_is_not_converted(self):
        cv, _ = converter(self)
        b = _support.Prefabs()
        root = pistol(b, cls="LeverActionFirearm")
        it, why = cv.item(L.Level(b.finish()), root, {"source": "s", "prefab": "Pistol"})
        self.assertIsNone(it)
        self.assertEqual(why, "It is a lever action (LeverActionFirearm), and the game has no gun of that action that "
                              "TubeKit builds on.")

    def test_guns_that_do_not_load_themselves_convert_on_their_own_action(self):
        """a first-game bolt action, break action, revolver, pump gun, and rolling block each get a template of its
        action, its look and points, and a note to bind its moving parts by hand. A template that takes no magazine
        gets no well point and no fit"""
        for cls, family in (("BoltActionRifle", "boltaction"), ("BreakActionWeapon", "breakaction"), ("Revolver", "revolver"),
                            ("TubeFedShotgun", "pump"), ("RollingBlock", "rollingblock"), ("Derringer", "breakaction")):
            with self.subTest(cls):
                cv, _ = converter(self)
                b = _support.Prefabs()
                root = pistol(b, cls=cls)
                lv = L.Level(b.finish())
                cv.arms.add({"source": "s", "prefab": "Pistol"}, lv, root, None)
                it, why = cv.item(lv, root, {"source": "s", "prefab": "Pistol"})
                self.assertIsNone(why)
                f = it["firearm"]
                row = T.gun_template(f["template"])
                self.assertEqual(row["family"], family, f["template"])
                self.assertEqual(f["parts"], [])                       # the first game's references are not read
                notes = "\n".join(it["_notes"])
                self.assertIn("Bind " + T.MANUAL_FAMILIES[family], notes)
                self.assertIn("muzzle", f["points"])
                self.assertIn("action", f["points"])
                self.assertNotIn("slideTravel", f)
                if not row["fit"]:
                    self.assertNotIn("well", f["points"])
                    self.assertNotIn("fits", f)
                # its own 9x19 caliber against a template of another: the gun names it
                if "RoundType_9x19mmParabellum" not in row["calibers"]:
                    self.assertEqual(f["calibers"], ["RoundType_9x19mmParabellum"])


def ry(deg):
    h = math.radians(deg) / 2
    return (0.0, math.sin(h), 0.0, math.cos(h))


class PartMotionTest(unittest.TestCase):
    """a bound part moves as the first game moved it: its interp style, axis, and values become the item package's part
    motion in the node's own frame"""

    # a safety that turns 22 degrees to safe, a trigger that turns 15 degrees, a hammer that turns back 60, and a slide
    # catch and a magazine release whose values do not move them
    TURNS = {"Safety_Interp": 1, "SafetyAxis": 0, "SafetyOff": 0.0, "SafetyOn": 22.0,
             "TriggerInterp": 1, "TriggerAxis": 0, "TriggerUnheld": 0.0, "TriggerHeld": 15.0,
             "Hammer_Interp": 1, "HammerAxis": 0, "HammerForward": 0.0, "HammerRearward": -60.0,
             "SlideReleaseInterp": 1, "SlideReleaseAxis": 0, "SlideReleaseDown": 0.0, "SlideReleaseUp": 0.0}

    def gun(self, fields):
        cv, _ = converter(self)
        b = _support.Prefabs()
        root = pistol(b, fields=fields)
        it, why = cv.item(L.Level(b.finish()), root, {"source": "s", "prefab": "Pistol"})
        self.assertIsNone(why)
        return {p["role"]: p for p in it["firearm"]["parts"]}, "\n".join(it["_notes"])

    def test_a_safety_and_a_trigger_that_turn(self):
        parts, notes = self.gun(self.TURNS)
        self.assertEqual(parts["safety"]["motion"], {"type": "rotation", "axis": "x", "at": {"fire": 0.0, "safe": 22.0}})
        self.assertEqual(parts["trigger"]["motion"], {"type": "rotation", "axis": "x", "at": {"rest": 0.0, "pulled": 15.0}})
        self.assertEqual(parts["hammer"]["motion"], {"type": "rotation", "axis": "x", "at": {"down": 0.0, "back": -60.0}})
        self.assertTrue(parts["safety"]["pivot"])
        # one plain line a part: the motion it takes, or why it keeps the template's
        self.assertIn("motion: safety Safety: turns about its own x, fire 0 and safe 22 degrees, as the first game moved it "
                      "(firearm.parts[].motion)", notes)
        self.assertIn("motion: slideStop Catch: moves as the template's slideStop, since the first game gives it no motion", notes)
        self.assertIn("motion: magazineCatch Release: moves as the template's magazineCatch, since the first game's Handgun "
                      "does not say how it moves it", notes)
        self.assertNotIn("motion", parts["slideStop"])
        self.assertIn("check in the game: each part that moves as the first game moved it reaches both ends in the right "
                      "place: trigger, hammer, safety", notes)
        self.assertIn("check in the game: each bound part moves with its part of the template: slide, slideStop, magazineCatch", notes)

    def test_a_trigger_that_slides(self):
        parts, notes = self.gun({"TriggerInterp": 0, "TriggerAxis": 2, "TriggerUnheld": 0.0, "TriggerHeld": -0.0096})
        self.assertEqual(parts["trigger"]["motion"], {"type": "linear", "axis": "z", "at": {"rest": 0.0, "pulled": -0.0096}})
        self.assertIn("motion: trigger Trigger: moves along its own z, rest 0 and pulled -9.6 mm", notes)

    def test_a_part_with_no_motion_fields_keeps_the_templates(self):
        parts, notes = self.gun({})
        for role in ("trigger", "hammer", "safety", "slideStop", "magazineCatch"):
            self.assertNotIn("motion", parts[role], role)
            self.assertIn(f"moves as the template's {role}, since the first game's Handgun does not say how it moves it", notes)
        self.assertIn("check in the game: each bound part moves with its part of the template", notes)
        self.assertNotIn("as the first game moved it", notes)

    def test_the_package_has_format_8_and_passes_the_reference_validator(self):
        cv, d = converter(self)
        b = _support.Prefabs()
        root = pistol(b, fields=self.TURNS)
        it, _ = cv.item(L.Level(b.finish()), root, {"source": "s", "prefab": "Pistol"})
        cv.writer.add_item(clean(it))
        cv.writer.definitions = cv.arms.definitions
        doc = cv.writer.write()
        self.assertEqual(doc["version"], 8)
        r = itempkg.read_folder(cv.out.root)
        self.assertIsNone(r["error"])
        self.assertEqual((r["skipped"], r["items"]), ([], ["Pistol"]))
        self.assertEqual(I.check_folder(cv.out.root), [])
        motions = {p["role"]: p["motion"] for p in r["itemData"][0]["firearm"]["parts"]}
        self.assertEqual((motions["safety"]["type"], motions["safety"]["axis"], motions["safety"]["at"]), ("rotation", "x", [0.0, 22.0]))
        self.assertIsNone(motions["slideStop"])

    def test_the_node_frame(self):
        m = A.motion_in_own_frame
        # modeled at its rest: the values as they are
        self.assertEqual(m(1, 0, {"fire": 0.0, "safe": 22.0}, [0, 0, 0], [0, 0, 0, 1]),
                         {"type": "rotation", "axis": "x", "at": {"fire": 0.0, "safe": 22.0}})
        # modeled turned 5 degrees about the axis: measured from there
        self.assertEqual(m(1, 0, {"fire": 5.0, "safe": 27.0}, [0, 0, 0], rx(5))["at"], {"fire": 0.0, "safe": 22.0})
        # modeled cocked: the hammer's values from its modeled turn, so down is a turn back to the first game's 0
        self.assertEqual(m(1, 0, {"down": 0.0, "back": -60.0}, [0, 0, 0], rx(-60))["at"], {"down": 60.0, "back": 0.0})
        # a move along the parent's z, the node modeled at z 0.01: from there
        self.assertEqual(m(0, 2, {"rest": 0.01, "pulled": 0.0004}, [0, 0, 0.01], [0, 0, 0, 1]),
                         {"type": "linear", "axis": "z", "at": {"rest": 0.0, "pulled": -0.0096}})
        # a node turned half round about y: the parent's z is its own -z, so the values change sign
        self.assertEqual(m(0, 2, {"rest": 0.0, "pulled": -0.0096}, [0, 0, 0], ry(180)),
                         {"type": "linear", "axis": "z", "at": {"rest": 0.0, "pulled": 0.0096}})
        # a node turned a quarter round about y: the parent's x is its own z
        self.assertEqual(m(1, 0, {"fire": 0.0, "safe": 22.0}, [0, 0, 0], ry(90))["axis"], "z")
        # turned 45 degrees about y: the parent's x is none of its own axes, so the part keeps the template's motion
        self.assertIn("none of its own axes", m(1, 0, {"fire": 0.0, "safe": 22.0}, [0, 0, 0], ry(45)))
        # further than a part's motion may go
        self.assertIn("further", m(0, 2, {"rest": 0.0, "pulled": 0.9}, [0, 0, 0], [0, 0, 0, 1]))

    def test_a_selector_takes_its_modes_positions(self):
        f = {"FireSelectorInterpStyle": 1, "FireSelectorAxis": 0,
             "FireSelectorModes": [{"ModeType": 3, "SelectorPosition": 0.0}, {"ModeType": 1, "SelectorPosition": 30.0},
                                   {"ModeType": 2, "SelectorPosition": 60.0}]}
        got = A.first_motion(f, A.MOTION_FIELDS["Handgun"]["selector"], "Handgun")
        self.assertEqual(got, (1, 0, {"safe": 0.0, "semi": 30.0, "auto": 60.0}))
        self.assertEqual(A.first_motion({"FireSelectorInterpStyle": 1, "FireSelectorAxis": 0, "FireSelectorModes": [{"ModeType": 1}]},
                                        A.MOTION_FIELDS["Handgun"]["selector"], "Handgun"), "the first game gives it no motion")


class MagazineAndRoundTest(unittest.TestCase):
    family = 4100

    def build(self, test_choices=None):
        cv, d = converter(self, choices=test_choices, items=[{"source": "s", "prefab": "Pistol"},
                                                             {"source": "s", "prefab": "Mag"},
                                                             {"source": "s", "prefab": "Cartridge"}])
        b = _support.Prefabs()
        gun, mag = pistol(b, family=self.family, hammer=False), magazine(b, family=self.family)
        rnd, live, spent = cartridge(b)
        lv = L.Level(b.finish())
        # the case: 38 mm long, an 11 mm head, its head 18 mm behind the origin. The live round reaches 28 mm ahead
        bounds_patch(self, {spent: [-0.0055, -0.0055, -0.018, 0.0055, 0.0055, 0.02],
                            live: [-0.0055, -0.0055, -0.018, 0.0055, 0.0055, 0.028]})
        specs = [({"source": "s", "prefab": n}, g) for n, g in (("Pistol", gun), ("Mag", mag), ("Cartridge", rnd))]
        for spec, g in specs:                      # all are recognized first, as Converter.run does
            cv.arms.add(spec, lv, g, None)
        out = {}
        for spec, g in specs:
            it, why = cv.item(lv, g, spec)
            self.assertIsNone(why, spec)
            out[spec["prefab"]] = it
        return cv, d, out

    def test_own_family_and_own_caliber(self):
        cv, d, out = self.build()
        gun, mag, rnd = (clean(out[k]) for k in ("Pistol", "Mag", "Cartridge"))
        defs = {x["id"]: x for x in cv.arms.definitions}
        self.assertEqual(defs["MagazineFit4100"], {"kind": "magazineFit", "id": "MagazineFit4100", "name": "Pistol magazine",
                                                  "template": "RC_Magazine_GPistol_9mm_FullSize"})
        self.assertEqual(defs["Caliber9001"]["template"], "RoundType_6_5mmGrendel")
        self.assertEqual(gun["firearm"]["fits"], ["own:MagazineFit4100"])
        m = mag["magazine"]
        self.assertEqual((m["template"], m["fit"], m["capacity"], m["visibleRounds"], m["follower"], m["spring"],
                          m["colliders"], m["hideTemplate"]),
                         ("GPistol_9mm_17rd_Magazine", "own:MagazineFit4100", 21, 21, "Follower", False, "nodes", "all"))
        self.assertNotIn("calibers", m)                     # 9x19 is the template's
        # the stack from the display rounds: each has no mesh of its own, so it is a 9x19 round (1.55 times its 19.2 mm
        # case) centered on its origin. The top one is at (0, 0.055, 0.01), the next 5 mm below
        st = m["stack"]
        self.assertEqual(st["top"]["rot"], [0.0, 0.0, 0.0, 1.0])
        for a, b2 in zip(st["top"]["pos"], (0.0, 0.055, 0.01 - 0.01920 * 1.55 / 2)):
            self.assertAlmostEqual(a, b2, places=4)
        self.assertEqual((st["spacing"], st["straight"], st["curveRadius"]), (0.005, 0.0, None))
        # the gun's well point is where the first game seats the magazine, whose root sits on it
        nodes = {n["name"]: n for n in gun["nodes"]}
        self.assertEqual(nodes[gun["firearm"]["points"]["well"]]["pos"], [0.0, -0.03, -0.01])
        self.assertNotIn("pos", mag["nodes"][0])
        self.assertNotIn("Round", {n["name"] for n in mag["nodes"]})   # the display rounds are the game's to draw
        r = rnd["round"]
        self.assertEqual((r["template"], r["caliber"]), ("Round_762x39mm_FMJ_PS", "own:Caliber9001"))
        self.assertEqual((r["liveNodes"], r["spentNodes"]), (["Live"], ["Spent"]))
        self.assertEqual((r["velocity"], r["projectiles"], r["projectile"]),
                         (790.0, 1, {"mass": 0.0081, "diameter": 0.0066, "length": 0.025}))
        self.assertEqual(rnd["nodes"][0]["pos"], [0.0, 0.0, 0.018])      # the case head at the origin
        self.assertNotIn("mass", rnd)                        # a round keeps its template's mass
        self.assertNotIn("colliders", json.dumps(rnd["nodes"]))

    def test_a_mapped_family_with_magazines_gets_a_fit_of_its_own(self):
        self.family = 39                # the first game's Glock family: the game's G-pistol fit
        cv, d, out = self.build()
        self.assertEqual(out["Mag"]["magazine"]["fit"], "own:MagazineFit39")
        self.assertEqual({x["id"]: x["template"] for x in cv.arms.definitions}["MagazineFit39"],
                         "RC_Magazine_GPistol_9mm_FullSize")
        self.assertEqual(out["Pistol"]["firearm"]["fits"], ["own:MagazineFit39"])
        self.assertIn("Its magazines get a fit of their own", "\n".join(out["Mag"]["_notes"]))

    def test_the_package_passes_the_reference_validator(self):
        cv, d, out = self.build()
        for it in out.values():
            cv.writer.add_item(clean(it))
        cv.writer.definitions = cv.arms.definitions
        doc = cv.writer.write()
        self.assertEqual((doc["version"], doc["minReader"]), (2, 2))
        r = itempkg.read_folder(cv.out.root)
        self.assertIsNone(r["error"])
        self.assertEqual(r["skipped"], [])
        self.assertEqual(sorted(r["items"]), ["Cartridge", "Mag", "Pistol"])
        self.assertEqual(I.check_folder(cv.out.root), [])
        # the caliber no gun of the package fires is named in a warning, as the format says
        self.assertTrue(any("Caliber9001" in w for w in r["warnings"]))

    def test_choices_are_kept(self):
        cv, d, out = self.build(test_choices="t.choices.json")
        path = cv.arms.choices.write()
        self.assertEqual(os.path.basename(path), "t.choices.json")
        with open(path, encoding="utf-8") as fh:
            ch = json.load(fh)
        self.assertEqual(ch["items"]["s:Pistol"]["template"], "G17Gen3")
        self.assertEqual(ch["fits"]["4100"]["own"]["template"], "RC_Magazine_GPistol_9mm_FullSize")
        # the author edits two choices. The next run keeps them, and the rest as written
        ch["items"]["s:Pistol"]["template"] = "M1911A1"
        ch["calibers"]["9001"]["own"]["name"] = "Long Six"
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(ch, fh)
        cv2, _ = converter(self, choices="t.choices.json")
        cv2.recipe.base = cv.recipe.base
        cv2.arms = A.Plan(cv2)
        b = _support.Prefabs()
        gun, rnd = pistol(b, family=4100, hammer=False), cartridge(b)[0]
        lv = L.Level(b.finish())
        for spec, g in (({"source": "s", "prefab": "Pistol"}, gun), ({"source": "s", "prefab": "Cartridge"}, rnd)):
            cv2.arms.add(spec, lv, g, None)
        it, _ = cv2.item(lv, gun, {"source": "s", "prefab": "Pistol"})
        self.assertEqual(it["firearm"]["template"], "M1911A1")
        self.assertIn("template M1911A1: your choice", "\n".join(it["_notes"]))
        cv2.item(lv, rnd, {"source": "s", "prefab": "Cartridge"})
        self.assertEqual({x["id"]: x["name"] for x in cv2.arms.definitions}["Caliber9001"], "Long Six")
        cv2.arms.choices.write()
        with open(path, encoding="utf-8") as fh:
            again = json.load(fh)
        self.assertEqual(again["items"]["s:Pistol"]["template"], "M1911A1")
        self.assertEqual(again["calibers"]["9001"]["own"]["name"], "Long Six")


def made_up_sheets(folder):
    """two template sheets with made-up numbers: a gun with a drawn slide, trigger, slide catch, and magazine release
    and a striker inside its slide, and a magazine of two columns"""
    os.makedirs(folder, exist_ok=True)
    objs = [{"name": "G", "path": "", "parent": None}]
    for path in ("S", "S/Striker", "T", "C", "R"):
        parent = path.rsplit("/", 1)[0] if "/" in path else ""
        objs.append({"name": path.split("/")[-1], "path": path, "parent": parent, "drawn": path != "S/Striker"})
    gun = {"format": "tubekit.template", "version": 1, "id": "G17Gen3", "contentId": "extref://footlong.base/G17Gen3",
           "kind": "firearm", "objects": objs,
           "roles": {"frame": "", "slide": "S", "hammer": "S/Striker", "trigger": "T", "slideStop": "C", "magazineCatch": "R"},
           "points": {"action": {"pos": [0, 0.01, 0.07]}, "well": {"pos": [0, -0.03, 0.04], "rot": list(rx(15))},
                      "mainGrip": {"pos": [0, -0.06, 0.03]}, "muzzle": {"pos": [0, 0.01, 0.18]}},
           "firearm": {"class": "SelfLoadingFirearm"}}
    mag = {"format": "tubekit.template", "version": 1, "id": "GPistol_9mm_17rd_Magazine", "contentId": "extref://footlong.base/M",
           "kind": "magazine", "objects": [{"name": "M", "path": "", "parent": None}],
           "magazine": {"arrangement": "DoubleColumnSingleFeed", "topRound": {"pos": [0, 0.02, -0.01], "rot": [0, 0, 0, 1]}}}
    for d in (gun, mag):
        with open(os.path.join(folder, d["id"] + ".template.json"), "w", encoding="utf-8") as fh:
            json.dump(d, fh)


class SheetTest(unittest.TestCase):
    def test_with_sheets_the_points_stay_the_models_and_the_report_measures(self):
        cv, d = converter(self, items=[{"source": "s", "prefab": "Pistol"}, {"source": "s", "prefab": "Mag"}])
        cv.sheets = os.path.join(d, "sheets")
        made_up_sheets(cv.sheets)
        cv.arms = A.Plan(cv)
        b = _support.Prefabs()
        gun, mag = pistol(b, family=4100, hammer=False), magazine(b)
        lv = L.Level(b.finish())
        for spec, g in (({"source": "s", "prefab": "Pistol"}, gun), ({"source": "s", "prefab": "Mag"}, mag)):
            cv.arms.add(spec, lv, g, None)
        it, _ = cv.item(lv, gun, {"source": "s", "prefab": "Pistol"})
        cv.item(lv, mag, {"source": "s", "prefab": "Mag"})
        f = it["firearm"]
        self.assertEqual(f["template"], "G17Gen3")       # the sheet's striker is no hammer, and the gun needs none
        nodes = {n["name"]: n for n in it["nodes"]}
        self.assertEqual(nodes[f["points"]["action"]]["pos"], [0.0, 0.03, round(0.05 - 0.0192 * 1.55 / 2, 5)])   # the model's own case head
        self.assertEqual(nodes[f["points"]["well"]]["pos"], [0.0, -0.03, -0.01])
        notes = "\n".join(it["_notes"])
        self.assertIn("placed: the sheet of G17Gen3 puts the template's points this far from yours", notes)
        self.assertIn("your chamber 40 mm", notes)        # the case head (0, 0.03, 0.0351) against (0, 0.01, 0.07)
        # the round's sheet would give the display rounds' length: it is asked for
        self.assertEqual(cv.arms.wanted, ["Round_9x19mm_FMJ_115gr"])

    def test_a_sheets_roles_count_only_what_is_drawn(self):
        cv, d = converter(self)
        cv.sheets = os.path.join(d, "sheets")
        made_up_sheets(cv.sheets)
        cv.arms = A.Plan(cv)
        self.assertEqual(cv.arms.roles_of("G17Gen3"), {"frame", "slide", "trigger", "slideStop", "magazineCatch"})
        self.assertIn("hammer", cv.arms.roles_of("M1911A1"))       # from the table, without a sheet
        self.assertEqual(cv.arms.wanted, [])                        # looking at roles asks for no sheet

    def test_without_sheets_the_report_names_them(self):
        cv, _ = converter(self)
        b = _support.Prefabs()
        root = pistol(b, hammer=False)
        cv.item(L.Level(b.finish()), root, {"source": "s", "prefab": "Pistol"})
        # the gun's sheet, and the round's for the length that puts the chamber at the case head
        self.assertEqual(cv.arms.wanted, ["G17Gen3", "Round_9x19mm_FMJ_115gr"])


def made_up_listing(folder):
    """a content listing with made-up items: two guns that can be templates (one the tables do not know), one that
    cannot, a magazine, and a caliber with one round"""
    base = "extref://footlong.base/"
    items = [
        {"id": base + "G17Gen3", "kind": "firearm", "template": True, "class": "SelfLoadingFirearm",
         "calibers": [base + "RoundType_9x19mmParabellum"], "fits": [base + "RC_Magazine_GPistol_9mm_FullSize"]},
        {"id": base + "NewPistol", "kind": "firearm", "template": True, "class": "SelfLoadingFirearm",
         "calibers": [base + "RoundType_10mmAuto"], "fits": [base + "RC_Magazine_New"]},
        {"id": base + "M1911A1", "kind": "firearm", "template": False, "class": "SelfLoadingFirearm"},
        {"id": base + "NewMag", "kind": "magazine", "fit": base + "RC_Magazine_GPistol_9mm_FullSize", "capacity": 20},
    ]
    doc = {"format": 1, "kind": "tubekit-content", "complete": True,
           "kinds": {"items": items, "calibers": [{"id": base + "RoundType_9x19mmParabellum", "rounds": [base + "Round_9x19mm_New"]}]}}
    os.makedirs(folder, exist_ok=True)
    with open(os.path.join(folder, "content.json"), "w", encoding="utf-8") as fh:
        json.dump(doc, fh)


class AdditionsTest(unittest.TestCase):
    def test_a_content_listing_says_which_guns_exist(self):
        d = _support.tmpdir(self)
        made_up_listing(d)
        data, why = T.Catalog.load(d)
        self.assertIsNone(why)
        cat = T.Catalog(data)
        ids = [g["id"] for g in cat.rows]
        self.assertIn("G17Gen3", ids)
        self.assertNotIn("M1911A1", ids)                     # not a template in this listing
        self.assertNotIn("AKM", ids)                         # not in the listing at all
        self.assertEqual(cat.gun("NewPistol")["family"], "other")   # known to the listing only: chosen when named
        self.assertEqual(cat.magazine_for_fit("RC_Magazine_GPistol_9mm_FullSize", 18), "NewMag")
        self.assertEqual(cat.round_for("RoundType_9x19mmParabellum"), "Round_9x19mm_New")
        self.assertIsNone(cat.round_for("RoundType_45ACP"))
        self.assertTrue(any("M1911A1" in n for n in cat.notes))
        self.assertEqual(T.Catalog.load(os.path.join(d, "nothing"))[0], None)
        # the converter chooses from it
        cv, _ = converter(self)
        cv.catalog = cat
        cv.arms = A.Plan(cv)
        b = _support.Prefabs()
        root = pistol(b, hammer=False)
        it, _ = cv.item(L.Level(b.finish()), root, {"source": "s", "prefab": "Pistol"})
        self.assertEqual(it["firearm"]["template"], "G17Gen3")

    def test_rails_come_from_the_sheet(self):
        cv, d = converter(self)
        cv.sheets = os.path.join(d, "sheets")
        made_up_sheets(cv.sheets)
        with open(os.path.join(cv.sheets, "G17Gen3.template.json"), encoding="utf-8") as fh:
            g = json.load(fh)
        # two rails underneath, one near the chamber and one further forward, and a muzzle mount that is never a rail
        g["points"].update({"rail:UnderNear": {"pos": [0, -0.02, 0.09]}, "rail:UnderFar": {"pos": [0, -0.02, 0.2]},
                            "rail:MuzzleMount": {"pos": [0, 0.01, 0.19]}})
        with open(os.path.join(cv.sheets, "G17Gen3.template.json"), "w", encoding="utf-8") as fh:
            json.dump(g, fh)
        cv.arms = A.Plan(cv)
        b = _support.Prefabs()
        root = pistol(b, hammer=False)
        it, _ = cv.item(L.Level(b.finish()), root, {"source": "s", "prefab": "Pistol"})
        pts = it["firearm"]["points"]
        # the made-up under rail sits 3 cm ahead of the chamber: the near rail (2 cm ahead of the action) is chosen
        self.assertIn("rail:UnderNear", pts)
        self.assertNotIn("rail:_RailMount", pts)
        self.assertNotIn("rail:MuzzleMount", pts)
        self.assertIn("the template's rail from its sheet", "\n".join(it["_notes"]))

    def test_a_rail_the_template_has_not_becomes_a_rail_of_its_own(self):
        # the made-up sheet of G17Gen3 has no rail: the first game's under mount becomes a rail of the gun's own (format 4)
        cv, d = converter(self)
        cv.sheets = os.path.join(d, "sheets")
        made_up_sheets(cv.sheets)
        cv.arms = A.Plan(cv)
        b = _support.Prefabs()
        root = pistol(b, hammer=False)
        it, _ = cv.item(L.Level(b.finish()), root, {"source": "s", "prefab": "Pistol"})
        f = it["firearm"]
        self.assertFalse([k for k in f["points"] if k.startswith("rail:")])
        self.assertEqual(f["rails"], [{"name": "Rail_UnderMount", "node": "Rail_UnderMount", "length": 0.04}])
        nodes = {n["name"]: n for n in it["nodes"]}
        rail = nodes["Rail_UnderMount"]
        # on the mount's own node, at the middle of its front and rear points, along +z, +y out of the rail: down
        self.assertEqual(rail["parent"], "_UnderMount")
        self.assertNotIn("pos", rail)
        for a, b2 in zip(rail["rot"], (0.0, 0.0, 1.0, 0.0)):
            self.assertAlmostEqual(abs(a), abs(b2), places=5)
        notes = "\n".join(it["_notes"])
        self.assertIn("the gun has a Picatinny rail of its own there, 40 mm long", notes)
        self.assertIn("one of the game's lights or lasers goes on and comes off", notes)
        # the package passes the format's validator as format 4
        cv.writer.add_item(clean(it))
        doc = cv.writer.write()
        self.assertEqual(doc["version"], 4)
        r = itempkg.read_folder(cv.out.root)
        self.assertIsNone(r["error"])
        self.assertEqual(r["skipped"], [])

    def test_the_wells_path_is_long_enough_to_start_below_the_grip(self):
        """with its own magazine converted with it, the well's path starts where the magazine's top is at the mouth of
        the gun's grip: the grip's wall around the magazine reaches 60 mm under the seat, the magazine's top is 55 mm
        above its root, the path leans 15 degrees. A rear grip wall well behind the magazine does not count"""
        cv, _ = converter(self, items=[{"source": "s", "prefab": "Pistol"}, {"source": "s", "prefab": "Mag"}])
        b = _support.Prefabs()
        eject = (0.0, -0.03 - 0.1 * math.cos(math.radians(15)), -0.01 - 0.1 * math.sin(math.radians(15)))
        root = pistol(b, hammer=False, eject=eject, family=4100)
        wall = b.go("GripWall", parent=root, pos=(0, -0.06, -0.027))
        collider(b, wall, (0.024, 0.06, 0.003))
        far = b.go("FarGrip", parent=root, pos=(0, -0.12, -0.09))
        collider(b, far, (0.024, 0.06, 0.02))
        mag = magazine(b, family=4100)
        lv = L.Level(b.finish())
        old = A._subtree_bounds
        A._subtree_bounds = lambda lv2, cache, g, r: [-0.01, -0.05, -0.015, 0.01, 0.055, 0.015] if g == mag else old(lv2, cache, g, r)
        self.addCleanup(setattr, A, "_subtree_bounds", old)
        for spec, g in (({"source": "s", "prefab": "Pistol"}, root), ({"source": "s", "prefab": "Mag"}, mag)):
            cv.arms.add(spec, lv, g, None)
        it, why = cv.item(lv, root, {"source": "s", "prefab": "Pistol"})
        self.assertIsNone(why)
        c, s = math.cos(math.radians(15)), math.sin(math.radians(15))
        reach = 0.06 * c + 0.0185 * s            # the wall's bottom back edge, 60 mm under the seat, 18.5 mm behind it
        top = 0.055 * c + 0.015 * s              # the magazine's top front corner
        nodes = {n["name"]: n for n in it["nodes"]}
        entry = nodes[it["firearm"]["points"]["wellEntry"]]["pos"]
        self.assertAlmostEqual(math.dist(entry, (0.0, -0.03, -0.01)), reach + top, places=4)
        notes = "\n".join(it["_notes"])
        self.assertIn(f"the well's path is {(reach + top) * 1000:.0f} mm long, so the game catches a magazine as its top "
                      f"reaches the well's mouth: the gun reaches {reach * 1000:.0f} mm below the seat around the "
                      f"magazine, and its magazine's top is {top * 1000:.0f} mm above its root", notes)
        self.assertIn("check in the game: a magazine slides into the well along the model's grip, from below it, and seats",
                      notes)

    def test_without_its_magazine_the_wells_path_measures_the_template_magazine(self):
        # no magazine converted with it: the template magazine's sheet gives the magazine's top, 60 mm above its root
        cv, d = converter(self)
        cv.sheets = os.path.join(d, "sheets")
        made_up_sheets(cv.sheets)
        p = os.path.join(cv.sheets, "GPistol_9mm_17rd_Magazine.template.json")
        with open(p, encoding="utf-8") as fh:
            sh = json.load(fh)
        sh["objects"].append({"name": "Body", "path": "Body", "parent": "", "drawn": True,
                              "box": {"center": [0, 0.0, 0], "size": [0.02, 0.12, 0.03]}})
        with open(p, "w", encoding="utf-8") as fh:
            json.dump(sh, fh)
        cv.arms = A.Plan(cv)
        b = _support.Prefabs()
        root = pistol(b, hammer=False, eject=(0.0, -0.08, -0.01))
        it, _ = cv.item(L.Level(b.finish()), root, {"source": "s", "prefab": "Pistol"})
        self.assertIn("the well's path is 60 mm long, so the game catches a magazine as its top reaches the well's mouth: "
                      "the gun reaches 0 mm below the seat around the magazine, and the top of the template magazine "
                      "GPistol_9mm_17rd_Magazine is 60 mm above its root, by its sheet", "\n".join(it["_notes"]))

    def test_a_wells_path_is_never_shorter_than_the_first_games(self):
        cv, _ = converter(self, items=[{"source": "s", "prefab": "Pistol"}, {"source": "s", "prefab": "Mag"}])
        b = _support.Prefabs()
        eject = (0.0, -0.03 - 0.15, -0.01)
        root = pistol(b, hammer=False, eject=eject, family=4100)
        mag = magazine(b, family=4100)
        lv = L.Level(b.finish())
        old = A._subtree_bounds
        A._subtree_bounds = lambda lv2, cache, g, r: [-0.01, -0.05, -0.015, 0.01, 0.055, 0.015] if g == mag else old(lv2, cache, g, r)
        self.addCleanup(setattr, A, "_subtree_bounds", old)
        for spec, g in (({"source": "s", "prefab": "Pistol"}, root), ({"source": "s", "prefab": "Mag"}, mag)):
            cv.arms.add(spec, lv, g, None)
        it, _ = cv.item(lv, root, {"source": "s", "prefab": "Pistol"})
        nodes = {n["name"]: n for n in it["nodes"]}
        self.assertAlmostEqual(nodes[it["firearm"]["points"]["wellEntry"]]["pos"][1], -0.18, places=5)
        self.assertIn("the well's path keeps the first game's eject distance, 150 mm, longer than 55 mm, where the gun "
                      "reaches 0 mm below the seat around the magazine, and its magazine's top is 55 mm above its root",
                      "\n".join(it["_notes"]))

    def test_the_wells_path_from_the_eject_point(self):
        # the first game drops an ejected magazine at its eject point: the line from it to the mount is the well's path
        cv, _ = converter(self)
        b = _support.Prefabs()
        eject = (0.0, -0.03 - 0.1 * math.cos(math.radians(15)), -0.01 - 0.1 * math.sin(math.radians(15)))
        root = pistol(b, hammer=False, eject=eject)
        it, _ = cv.item(L.Level(b.finish()), root, {"source": "s", "prefab": "Pistol"})
        pts = it["firearm"]["points"]
        nodes = {n["name"]: n for n in it["nodes"]}
        for a, b2 in zip(nodes[pts["wellEntry"]]["pos"], eject):
            self.assertAlmostEqual(a, b2, places=5)
        self.assertEqual(nodes[pts["well"]]["pos"], [0.0, -0.03, -0.01])
        notes = "\n".join(it["_notes"])
        self.assertIn("the well's path: from the mount toward the first game's magazine eject point", notes)
        # with no magazine of its own and no sheet of the template's magazine, the first game's distance is kept
        self.assertIn("the well's path keeps the first game's eject distance, 100 mm: no magazine of its own is "
                      "converted with it, and no sheet of a template magazine measures one", notes)
        self.assertIn("100 mm, running up and forward 15.0 degrees from the gun's up", notes)
        self.assertIn("the magazine trigger's up axis 0.0", notes)
        # a well entry and nothing else of format 4 (the rail is the template's): the package is version 4
        self.assertNotIn("rails", it["firearm"])
        cv.writer.add_item(clean(it))
        self.assertEqual(cv.writer.write()["version"], 4)
        # an eject point on the mount gives no direction: the template's path is kept, and the notes say so
        cv2, _ = converter(self)
        b = _support.Prefabs()
        root = pistol(b, hammer=False, eject=(0.0, -0.03, -0.01))
        it, _ = cv2.item(L.Level(b.finish()), root, {"source": "s", "prefab": "Pistol"})
        self.assertNotIn("wellEntry", it["firearm"]["points"])
        self.assertIn("eject point is on the mount, so it gives no direction, and the template's path is kept", "\n".join(it["_notes"]))

    def test_a_choices_file_anywhere_and_the_report_id(self):
        cv, d = converter(self)
        elsewhere = os.path.join(d, "else", "where", "picked.json")
        cv.choices_path = elsewhere
        cv.arms = A.Plan(cv)
        b = _support.Prefabs()
        root = pistol(b)
        it, _ = cv.item(L.Level(b.finish()), root, {"source": "s", "prefab": "Pistol", "id": "MyPistol"})
        self.assertEqual(cv.arms.choices.write(), os.path.abspath(elsewhere))
        self.assertTrue(os.path.isfile(elsewhere))
        self.assertEqual(it.pop("_armsKey"), "s:Pistol")
        self.assertEqual(cv.arms.report()["items"]["s:Pistol"]["id"], "MyPistol")


class RecipeTest(unittest.TestCase):
    def test_recipe_fields_of_the_new_kinds(self):
        ok = {"format": "tubekit.recipe", "version": 1, "choices": "mine.choices.json",
              "sources": [{"id": "s", "files": ["x"], "own": True}],
              "items": [{"source": "s", "prefab": "P", "kind": "firearm", "template": "G17Gen3", "mainGrip": "copied",
                         "parts": [{"role": "slide", "node": "Slide"}], "points": {"stock": None}}]}
        R.parse(ok)
        bad = json.loads(json.dumps(ok))
        bad["items"][0].update(kind="gun", mainGrip="sideways", parts=[{"role": "slide"}], points={"muzzle": 3})
        bad["choices"] = "../x.txt"
        with self.assertRaises(R.RecipeError) as e:
            R.parse(bad)
        msg = str(e.exception)
        for want in ("items[0].kind", "items[0].mainGrip", "items[0].parts", "items[0].points", "choices"):
            self.assertIn(want, msg)


if __name__ == "__main__":
    unittest.main()
