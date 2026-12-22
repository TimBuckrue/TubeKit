"""First-game mods with scripts of their own: what the converter says about scripts it cannot convert, items chosen by
their spawner entry (as OtherLoader registers them), and sprites drawn as flat pictures. Everything here is made up:
a player item with buttons and a slot, a cassette-like item that names a sound and an effect prefab, and a manual
with a sprite page. No real mod's content is used."""
import os
import sys
import types
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _support  # noqa: E402
from _support import pptr  # noqa: E402

from tubekit_py import modscan  # noqa: E402
from tubekit_py import recipe as R  # noqa: E402
from tubekit_py import scripts as SC  # noqa: E402
from tubekit_py.convert import Converter  # noqa: E402
from tubekit_py.unity import level as L  # noqa: E402

OWN_DLL = "Made_Up_Player.dll"
# the fields every first-game physical object carries (a few of them, in their order), the last one closing the base
PHYS = {"ControlType": 1, "IsSimpleInteract": 0, "PoseOverride": pptr(0), "m_colliders": [], "ObjectWrapper": pptr(0),
        "SpawnLockable": 0, "Harnessable": 1, "m_containedObjects": []}
INTERACTIVE = {"ControlType": 0, "IsSimpleInteract": 1, "PoseOverride": pptr(0), "m_colliders": []}


def box(b, g, trigger=False):
    return b.comp(g, "BoxCollider", {"m_Enabled": 1, "m_IsTrigger": 1 if trigger else 0, "m_Center": {"x": 0, "y": 0, "z": 0},
                                     "m_Size": {"x": 0.1, "y": 0.1, "z": 0.1}})


def clip(b, name, seconds):
    pid = b._pid()
    _support.FakeObj(b.f, pid, "AudioClip", {"m_Name": name, "m_Length": seconds})
    return pid


def fvrobject(b, item_id, display, asset):
    pid = b._pid()
    sid = b._pid()
    _support.FakeObj(b.f, sid, "MonoScript", {}, types.SimpleNamespace(m_ClassName="FVRObject", m_Namespace="FistVR",
                                                                         m_AssemblyName="Assembly-CSharp.dll"))
    _support.FakeObj(b.f, pid, "MonoBehaviour", {"m_GameObject": pptr(0), "m_Enabled": 1, "m_Script": pptr(sid),
                                                  "m_Name": item_id, "m_anvilPrefab": {"AssetName": asset},
                                                  "ItemID": item_id, "DisplayName": display, "Category": 41})
    return pid


def made_up_mod():
    """a player that takes a cassette, a cassette whose end spawns a blast, and the item data that lists them"""
    b = _support.Prefabs()
    # an effect prefab, not an item
    fx = b.go("Blast", asset="assets/fx/blast.prefab")
    b.comp(fx, "ParticleSystem", {})
    b.script(fx, "GrenadeExplosion", {"ExplosionRadius": 10.0})
    # the cassette
    tape = b.go("Cassette(One)", asset="assets/cassette(one).prefab")
    b.comp(tape, "Rigidbody", {"m_Mass": 0.02, "m_Drag": 0, "m_AngularDrag": 0.02, "m_UseGravity": 1})
    box(b, tape, trigger=True)
    phys = b.go("phys", parent=tape)
    col = box(b, phys)
    spawn = b.go("SpawnPoint", parent=tape)
    song = clip(b, "SongOne", 200.0)
    # the player
    player = b.go("Player", asset="assets/player.prefab")
    b.comp(player, "Rigidbody", {"m_Mass": 1.0, "m_Drag": 0, "m_AngularDrag": 0.05, "m_UseGravity": 1})
    slot = b.go("Slot", parent=player)
    box(b, slot, trigger=True)
    src = b.go("Audio", parent=player)
    asrc = b.comp(src, "AudioSource", {"m_Enabled": 1, "m_audioClip": pptr(0), "m_PlayOnAwake": True})
    buttons = []
    for n in ("Play", "Stop"):
        g = b.go(n, parent=player)
        box(b, g, trigger=True)
        buttons.append(g)
    click = clip(b, "Click", 0.2)
    pmb = b.script(player, "Player", dict(PHYS, audioSource=pptr(asrc), clickSound=pptr(click), slot=pptr(slot),
                                          speed=2.0, debug=0), assembly=OWN_DLL, namespace="maker")
    for g in buttons:
        b.script(g, "PlayerButton", dict(INTERACTIVE, buttonType=0, player=pptr(pmb)), assembly=OWN_DLL, namespace="maker")
    b.script(slot, "SlotTrigger", {"player": pptr(pmb), "maxDistance": 0.05}, assembly=OWN_DLL, namespace="maker")
    # the item data: the cassette's prefab names the player's definition as itself, as a mod can by mistake
    player_obj = fvrobject(b, "MadeUpPlayer", "MadeUpPlayer", "Assets/player.prefab")
    tape_obj = fvrobject(b, "MadeUpCassette", "MadeUpCassette", "Assets/cassette(one).prefab")
    b.script(tape, "Cassette", dict(PHYS, ObjectWrapper=pptr(player_obj), song=pptr(song), currentTime=0.0,
                                    prefabsOnEnd=[pptr(fx)], endSpawnPoints=[pptr(spawn)], collidersToDisable=[pptr(col)]),
             assembly=OWN_DLL, namespace="maker")
    lv_player = b.f.objects[pmb].read_typetree()
    lv_player["ObjectWrapper"] = pptr(player_obj)
    # OtherLoader's spawner entries: named by reference only, as MeatKit writes them
    eid = b._pid()
    _support.FakeObj(b.f, eid, "MonoScript", {}, types.SimpleNamespace(m_ClassName="ItemSpawnerEntry",
                                                                         m_Namespace="OtherLoader", m_AssemblyName="OtherLoader.dll"))
    for main, name, sec, listed in ((player_obj, "Made Up Player", [tape_obj], 1), (tape_obj, "Cassette One", [], 0)):
        _support.FakeObj(b.f, b._pid(), "MonoBehaviour", {
            "m_GameObject": pptr(0), "m_Enabled": 1, "m_Script": pptr(eid), "m_Name": "Entry", "MainObjectID": "",
            "SecondaryObjectIDs": [], "MainObjectObj": pptr(main), "SecondaryObjs": [pptr(x) for x in sec],
            "EntryPath": "ToolsToys/Utility/" + name, "DisplayName": name, "IsDisplayedInMainEntry": listed})
    files = b.finish()
    return L.Level(files), dict(tape=tape, player=player, fx=fx), files


class SourceDouble:
    """an opened source over the made-up file (the converter's Source has files and level())"""

    def __init__(self, files):
        self.files = files
        self.unity_version = "5.6.7f1"

    def level(self, name=None):
        return L.Level(self.files, name)


class ScriptTest(unittest.TestCase):
    def test_base_and_own_fields(self):
        self.assertEqual(SC.base_of(dict(PHYS, x=1))[0], "physical")
        self.assertEqual(SC.base_of(dict(INTERACTIVE, x=1))[0], "interactive")
        self.assertEqual(SC.base_of({"player": pptr(1)})[0], "plain")
        self.assertEqual([n for n, _ in SC.own_fields(dict(PHYS, song=pptr(5), speed=2.0))], ["song", "speed"])
        self.assertEqual([n for n, _ in SC.own_fields(dict(INTERACTIVE, kind=1))], ["kind"])
        self.assertEqual([n for n, _ in SC.own_fields({"m_Enabled": 1, "m_Name": "", "delay": 1.0})], ["delay"])

    def test_described_from_its_fields(self):
        lv, roots, _ = made_up_mod()
        mb = lv.script(roots["tape"], "Cassette")
        d = SC.describe(lv, roots["tape"], mb)
        self.assertEqual((d["class"], d["assembly"], d["base"]), ("Cassette", OWN_DLL, "physical"))
        f = dict(d["fields"])
        self.assertEqual(f["song"], "the sound SongOne (200.0 s)")
        self.assertEqual(f["prefabsOnEnd"], "the prefab Blast (particles, GrenadeExplosion)")
        self.assertEqual(f["endSpawnPoints"], "node SpawnPoint")
        self.assertEqual(f["collidersToDisable"], "the box collider on node phys")
        self.assertIn("plays sounds, spawns prefabs, and switches colliders", SC.what_it_did(d))

    def test_inspect_names_the_base(self):
        lv, roots, _ = made_up_mod()
        _, info = modscan.classify_prefab(lv, roots["player"])
        self.assertEqual(info["foreignBases"][f"PlayerButton ({OWN_DLL})"],
                         "a first-game interactive part (FVRInteractiveObject)")


class ConvertScriptedTest(unittest.TestCase):
    def converter(self, out):
        rc = R.parse({"format": "tubekit.recipe", "version": 1, "name": "t", "contentModule": "maker.player",
                      "sources": [{"id": "s", "files": ["x"], "own": True}],
                      "defaults": {"grab": {"copyFrom": "Laser_Nstar"}},
                      "items": [{"source": "s", "prefab": "Player"}]}, out, "t.json")
        return Converter(rc, out, log=lambda *_: None)

    def test_spawner_entries_named_by_reference(self):
        _, _, files = made_up_mod()
        sp = modscan._spawner_entries(SourceDouble(files))
        self.assertEqual(sorted(sp), ["MadeUpCassette", "MadeUpPlayer"])
        self.assertEqual(sp["MadeUpPlayer"]["secondaries"], ["MadeUpCassette"])
        self.assertEqual(sp["MadeUpPlayer"]["name"], "Made Up Player")
        self.assertFalse(sp["MadeUpCassette"]["listed"])

    def test_player_notes_and_report(self):
        d = _support.tmpdir(self)
        cv = self.converter(d)
        lv, roots, _ = made_up_mod()
        it, why = cv.item(lv, roots["player"], {"source": "s", "prefab": "Player"})
        self.assertIsNone(why)
        notes = it.pop("_notes")
        scripts = it.pop("_scripts")
        work = "\n".join(notes)
        self.assertIn(f"node Player: the component Player ({OWN_DLL}) is not converted. It is a first-game physical "
                      "object (FVRPhysicalObject) with its own behavior: by its fields, it plays sounds", work)
        self.assertIn("audioSource = the sound source on node Audio", work)
        self.assertIn("clickSound = the sound Click (0.2 s)", work)
        self.assertIn("speed = 2", work)
        self.assertNotIn("debug = ", work)                       # a setting of 0 says nothing
        self.assertIn(f"nodes Play and Stop: the component PlayerButton ({OWN_DLL})", work)
        self.assertIn("first-game interactive part (FVRInteractiveObject)", work)
        self.assertIn("player = the component Player on node Player", work)
        self.assertIn(f"Its code is in {OWN_DLL}, which is never loaded", work)
        self.assertIn("node Audio: its sound source is empty in the prefab", work)
        self.assertEqual([s["class"] for s in scripts], ["Player", "SlotTrigger", "PlayerButton"])
        self.assertEqual(scripts[2]["nodes"], ["Play", "Stop"])

    def test_item_is_the_one_its_spawner_entry_lists(self):
        d = _support.tmpdir(self)
        cv = self.converter(d)
        lv, roots, files = made_up_mod()
        cv.spawner.update(modscan._spawner_entries(SourceDouble(files)))
        chosen = Converter.fvrobject(types.SimpleNamespace(sources=[SourceDouble(files)]), "MadeUpCassette")
        it, why = cv.item(lv, roots["tape"], {"source": "s", "itemId": "MadeUpCassette", "_wrapper": chosen})
        self.assertIsNone(why)
        self.assertEqual((it["id"], it["name"]), ("MadeUpCassette", "Cassette One"))
        work = "\n".join(it.pop("_notes"))
        self.assertIn("its prefab names the item MadeUpPlayer as itself (ObjectWrapper). It is converted as "
                      "MadeUpCassette", work)
        self.assertIn("listed it only beside MadeUpPlayer", work)
        self.assertIn("prefabsOnEnd = the prefab Blast", work)
        # without the spawner's choice, the prefab's own (mistaken) name would be used, as before
        it2, _ = cv.item(lv, roots["tape"], {"source": "s", "prefab": "Cassette(One)"})
        self.assertEqual(it2["id"], "MadeUpPlayer")


class SpriteTest(unittest.TestCase):
    def test_a_sprite_page_becomes_a_flat_picture(self):
        b = _support.Prefabs()
        root = b.go("Manual", asset="assets/manual.prefab")
        page = b.go("Page", parent=root)
        tex = b._pid()
        _support.FakeObj(b.f, tex, "Texture2D", {"m_Name": "PagePicture", "m_Width": 400, "m_Height": 200,
                                                  "m_TextureFormat": 3}, types.SimpleNamespace(m_Name="PagePicture"))
        spr = b._pid()
        _support.FakeObj(b.f, spr, "Sprite", {"m_Name": "PageSprite", "m_PixelsToUnits": 100.0, "m_Pivot": {"x": 0.5, "y": 0.5},
                                               "m_Rect": {"x": 0, "y": 0, "width": 400, "height": 200},
                                               "m_RD": {"texture": pptr(tex), "settingsRaw": 64,
                                                        "textureRect": {"x": 0, "y": 0, "width": 400, "height": 200}}})
        b.comp(page, "SpriteRenderer", {"m_Enabled": 1, "m_Sprite": pptr(spr), "m_Materials": [],
                                        "m_Color": {"r": 1, "g": 1, "b": 1, "a": 1}, "m_FlipX": 0, "m_FlipY": 0})
        lv = L.Level(b.finish())
        d = _support.tmpdir(self)
        cv = ConvertScriptedTest.converter(None, d)
        it, why = cv.item(lv, root, {"source": "s", "prefab": "Manual"})
        self.assertIsNone(why)
        nd = {n["name"]: n for n in it["nodes"]}["Page"]
        self.assertEqual(len(nd["materials"]), 1)
        mesh = cv.writer.meshes.index[nd["mesh"]]
        self.assertEqual((mesh["v"], mesh["i"]), (4, 6))
        self.assertEqual(mesh["bounds"][:2] + mesh["bounds"][3:5], [-2.0, -1.0, 2.0, 1.0])
        mat = next(m for m in cv.writer.materials if m["id"] == nd["materials"][0])
        self.assertTrue(mat["twoSided"])
        self.assertEqual(mat["blend"], "opaque")
        self.assertIn("drawn as a flat picture", "\n".join(it["_notes"]))


if __name__ == "__main__":
    unittest.main()
