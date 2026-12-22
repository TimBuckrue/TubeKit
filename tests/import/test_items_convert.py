"""The item package writer and its check (format 1), and the conversion of a
made-up first-game prefab into an item: nodes, colliders, roles, the attachment, the grab point, and the hand-work list.
The made-up prefab is fed to the layers above the file reader (tests\\import\\_support.py)."""
import copy
import json
import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _support  # noqa: E402
from _support import pptr  # noqa: E402
from PIL import Image  # noqa: E402

from tubekit_py import items as I  # noqa: E402
from tubekit_py import origin as O  # noqa: E402
from tubekit_py import recipe as R  # noqa: E402
from tubekit_py.convert import Converter  # noqa: E402
from tubekit_py.unity import level as L  # noqa: E402
from tubekit_py.unity import meshes as MS  # noqa: E402
from tubekit_py.unity import textures as T  # noqa: E402
from test_formats import quad  # noqa: E402


def sample_package(folder):
    w = I.PackageWriter(folder, source="test")
    tid = w.textures.add_generated("base", Image.new("RGBA", (16, 16), (90, 90, 90, 255)), T.DXT1, False)
    w.add_material({"id": "Body", "base": tid, "normal": None, "packed": None, "emissionMap": None, "color": [1, 1, 1, 1],
                    "normalScale": 1.0, "roughness": 0.5, "metal": 0.0, "emission": [0, 0, 0], "cutout": 0.0,
                    "twoSided": False, "blend": "opaque", "tiling": [1, 1], "offset": [0, 0]})
    mid = w.add_mesh(quad())
    sid = w.add_sound("click", b"RIFF" + (36).to_bytes(4, "little") + b"WAVEfmt " + (16).to_bytes(4, "little")
                      + bytes([1, 0, 1, 0, 0x44, 0xAC, 0, 0, 0x88, 0x58, 1, 0, 2, 0, 16, 0]) + b"data" + (0).to_bytes(4, "little"))
    w.add_item({"id": "Box", "kind": "attachment", "name": "Box", "mass": 0.3,
        "toggles": [{"name": "Light", "button": "secondary", "on": False, "soundOn": sid}], "nodes": [
        {"name": "Root", "parent": None, "mesh": mid, "materials": ["Body", "Body"],
         "colliders": [{"shape": "box", "center": [0, 0, 0], "size": [1, 1, 0.1], "surface": "MildSteel_10mm"}]},
        {"name": "Point", "parent": "Root", "role": "attachPoint"},
        {"name": "Beam", "parent": "Root", "showWhen": "Light", "primitive": "sphere", "materials": ["Body"],
         "light": {"type": "spot", "color": [4.5, 4.5, 4.5], "intensity": 0.5, "range": 150, "spotAngle": 40,
                   "innerAngle": 35.2, "shadows": False}},
        {"name": "Sensor", "parent": "Root", "role": "mountTrigger", "colliders": [{"shape": "box", "size": [0.1, 0.1, 0.1]}]}],
        "grab": {"points": [{"copyFrom": "Laser_Nstar", "node": "Root"}]},
        "attachment": {"kind": "other", "mounts": ["extref://footlong.base/1913Rail"], "railFootprint": [-0.5, 0.5]},
        "sounds": {"attach": sid}, "vendo": {"name": "Box", "folders": ["game:ToolsAndToys"]}})
    return w.write()


class PackageTest(unittest.TestCase):
    def test_written_package_passes_its_check(self):
        d = _support.tmpdir(self)
        doc = sample_package(d)
        self.assertEqual(doc["format"], "tubekit.items")
        self.assertEqual(doc["minReader"], 1)
        self.assertEqual(doc["materials"][0]["base"], "tex/base.f45t")
        self.assertTrue(os.path.isfile(os.path.join(d, "tex", "base.f45t")))
        self.assertEqual(I.check_folder(d), [])

    def test_package_mistakes_make_it_unavailable(self):
        d = _support.tmpdir(self)
        doc = sample_package(d)
        bad = copy.deepcopy(doc)
        bad["meshes"][0]["sub"][0] = [0, 4]
        p, _ = I.check_doc(bad, d)
        self.assertIn("items.json: meshes[0].sub[0]: the index count must be a multiple of 3.", p)
        bad = copy.deepcopy(doc)
        bad["materials"].append(dict(bad["materials"][0]))
        self.assertTrue(any("is used twice" in x for x in I.check_doc(bad, d)[0]))
        bad = copy.deepcopy(doc)
        bad["minReader"] = 2
        self.assertIn("This package needs a newer TubeKit (item package format 2).", I.check_doc(bad, d)[0])
        bad = copy.deepcopy(doc)
        bad["materials"][0]["base"] = "../outside.f45t"
        self.assertTrue(I.check_doc(bad, d)[0])

    def test_item_mistakes_skip_the_item(self):
        d = _support.tmpdir(self)
        doc = sample_package(d)
        cases = [
            (lambda it: it["nodes"][3]["colliders"][0].update(size=[0, 1, 1]), "nodes[3].colliders[0].size"),
            (lambda it: it["nodes"][1].update(parent="Nope"), "nodes[1].parent"),
            (lambda it: it["nodes"][0].update(materials=["Body"]), "nodes[0].materials"),
            (lambda it: it.update(kind="round"), "Kind round is reserved."),
            (lambda it: it.update(kind="wand"), "Kind 'wand' is unknown."),
            (lambda it: it["grab"]["points"][0].pop("copyFrom"), "grab.points[0].copyFrom"),
            (lambda it: it["nodes"][1].update(role="mountTrigger"), "a mountTrigger node needs a box collider"),
            (lambda it: it["nodes"][0].update(role="attachPoint"), "attachPoint is on two nodes"),
            (lambda it: it["attachment"].update(railFootprint=[1, 0]), "attachment.railFootprint"),
            (lambda it: it.update(kind="prop"), "nodes[1].role"),
            (lambda it: it["nodes"][0].update(rot=[0, 0, 0, 2]), "nodes[0].rot"),
            (lambda it: it["nodes"][1].update(showWhen="Beam"), "nodes[1].showWhen: no toggle of the item is named Beam."),
            (lambda it: it["nodes"][1].update(light={"type": "spot", "spotAngle": 30, "innerAngle": 40}), "nodes[1].light.innerAngle"),
            (lambda it: it["nodes"][1].update(light={"type": "area"}), "nodes[1].light.type"),
            (lambda it: it["nodes"][1].update(primitive="sphere", materials=["Body", "Body"]), "nodes[1].materials"),
            (lambda it: it["nodes"][0].update(primitive="cube"), "nodes[0].primitive"),
            (lambda it: it.update(toggles=[{"name": "L"}, {"name": "L"}]), "toggles[1].name"),
            (lambda it: it.update(toggles=[{"name": "L", "button": "grip"}]), "toggles[0].button"),
            (lambda it: it.update(toggles=[{"name": "L", "soundOn": "nope"}]), "toggles[0].soundOn"),
        ]
        for change, want in cases:
            bad = copy.deepcopy(doc)
            change(bad["items"][0])
            p, skipped = I.check_doc(bad, d)
            self.assertEqual(p, [], want)
            self.assertIn("Box", skipped, want)
            self.assertIn(want, skipped["Box"], (want, skipped["Box"]))

    def test_duplicate_keys_are_refused(self):
        p = os.path.join(_support.tmpdir(self), "items.json")
        with open(p, "w") as f:
            f.write('{"format": "tubekit.items", "format": "x", "version": 1, "items": []}')
        with self.assertRaises(ValueError):
            I.load(p)


def nodes_of(it):
    return {n["name"]: n for n in it["nodes"]}


def flashlight_like():
    """a made-up first-game attachment with the parts the converter reads"""
    b = _support.Prefabs()
    root = b.go("Light", asset="assets/light.prefab")
    body = b.go("Body", parent=root, pos=(0, 0.01, 0))
    b.comp(body, "MeshFilter", {"m_Mesh": pptr(10209, 1)})            # Unity's built-in plane: no counterpart
    b.comp(body, "MeshRenderer", {"m_Enabled": 1, "m_Materials": []})
    sensor = b.go("_Sensor", parent=root, pos=(0, -0.005, 0), scale=(0.02, 0.01, 0.05))
    b.comp(sensor, "BoxCollider", {"m_Enabled": 1, "m_IsTrigger": 1, "m_Center": {"x": 0, "y": 0, "z": 0}, "m_Size": {"x": 1, "y": 1, "z": 1}})
    phys = b.go("Phys", parent=root)
    cube = b.go("Cube", parent=phys, pos=(0, 0.01, 0), scale=(0.02, 0.02, 0.05))
    b.comp(cube, "BoxCollider", {"m_Enabled": 1, "m_IsTrigger": 0, "m_Center": {"x": 0, "y": 0, "z": 0}, "m_Size": {"x": 1, "y": 1, "z": 1}})
    cube2 = b.go("Cube", parent=phys, pos=(0, 0, 0.02))
    b.comp(cube2, "CapsuleCollider", {"m_Enabled": 1, "m_IsTrigger": 0, "m_Center": {"x": 0, "y": 0, "z": 0}, "m_Radius": 0.01, "m_Height": 0.04, "m_Direction": 2})
    pose = b.go("PoseOverride", parent=root, pos=(0, 0.03, -0.03), rot=(0.382683, 0, 0, 0.92388))
    parts = b.go("LightParts", parent=root, active=False)
    lamp = b.go("Lamp", parent=parts, pos=(0, 0.01, 0.03))
    b.comp(lamp, "Light", {"m_Enabled": 1, "m_Type": 0, "m_Color": {"r": 4.5, "g": 4.5, "b": 4.5, "a": 1},
                           "m_Intensity": 1.0, "m_Range": 150.0, "m_SpotAngle": 40.0, "m_Shadows": {"m_Type": 0},
                           "m_Cookie": pptr(0)})
    glow = b.go("Glow", parent=parts, scale=(0.01, 0.02, 0.02))
    b.comp(glow, "MeshFilter", {"m_Mesh": pptr(10207, 1)})            # Unity's built-in sphere: a primitive
    b.comp(glow, "MeshRenderer", {"m_Enabled": 1, "m_Materials": []})
    iface = b.go("_Interface", parent=root, active=False)
    b.script(iface, "LaserLightAttachment", {"Light": pptr(lamp), "LightParts": pptr(parts), "LL": pptr(0), "Settings": [
        {"DisplayName": "Off", "LightMode": 0, "LightIntensityRange": {"x": 1, "y": 2}, "LightAngleRange": {"x": 40, "y": 15}, "LightRange": 150},
        {"DisplayName": "On Low", "LightMode": 1, "LightIntensityRange": {"x": 0.5, "y": 1}, "LightAngleRange": {"x": 40, "y": 15}, "LightRange": 120}]})
    off = b.go("Hidden", parent=root, active=False)
    b.comp(off, "BoxCollider", {"m_Enabled": 1, "m_IsTrigger": 0, "m_Center": {"x": 0, "y": 0, "z": 0}, "m_Size": {"x": 1, "y": 1, "z": 1}})
    b.comp(root, "Rigidbody", {"m_Mass": 0.2, "m_Drag": 0.1, "m_AngularDrag": 0.05, "m_UseGravity": 1, "m_IsKinematic": 0})
    b.script(root, "FVRFireArmAttachment", {"ObjectWrapper": pptr(0), "SpawnLockable": 1, "PoseOverride": pptr(pose),
                                            "Type": 0, "Sensor": pptr(sensor), "AttachmentInterface": pptr(iface),
                                            "AudClipAttach": {"Clips": []}, "AudClipDettach": {"Clips": []},
                                            "IsBiDirectional": 1})
    b.script(root, "SomeLibraryThing", {}, assembly="Library.mm.dll", namespace="")
    b.f.externals.append(type("E", (), {"path": "library/unity default resources"})())
    return L.Level(b.finish()), root


class ConvertTest(unittest.TestCase):
    def converter(self, out, defaults=None):
        rc = R.parse({"format": "tubekit.recipe", "version": 1, "name": "t",
                      "sources": [{"id": "s", "files": ["x"], "own": True}],
                      "defaults": defaults if defaults is not None else {"grab": {"copyFrom": "Laser_Nstar"}, "railSoundsFrom": "Laser_Nstar"},
                      "items": [{"source": "s", "prefab": "Light"}]}, out, "t.json")
        return Converter(rc, out, log=lambda *_: None)

    def test_level_reader(self):
        lv, root = flashlight_like()
        self.assertEqual(lv.prefabs(), {"Light": root})
        self.assertEqual(lv.prefab_by_asset("ASSETS/light.prefab"), root)
        cube = lv.find("Cube")[0]
        self.assertEqual(lv.path(cube), "Light/Phys/Cube")
        self.assertEqual(lv.node_path(cube, root), "Phys/Cube")
        self.assertAlmostEqual(lv.world_of_go(cube)[7], 0.01)
        self.assertFalse(lv.active(lv.find("Hidden")[0]))
        self.assertEqual(lv.script_info(lv.script(root, "SomeLibraryThing")), ("Library.mm.dll", "", "SomeLibraryThing"))
        self.assertIsNotNone(lv.script_with(root, "Sensor", "AttachmentInterface"))
        self.assertEqual(len(list(lv.walk(root, active_only=True))), 7)
        self.assertEqual(len(list(lv.walk(root))), 12)

    def test_attachment_item(self):
        d = _support.tmpdir(self)
        cv = self.converter(d)
        lv, root = flashlight_like()
        it, why = cv.item(lv, root, {"source": "s", "prefab": "Light", "id": "Light"})
        self.assertIsNone(why)
        self.assertEqual(it["kind"], "attachment")
        names = [n["name"] for n in it["nodes"]]
        self.assertEqual(names, ["Light", "Body", "_Sensor", "Phys", "Cube", "Cube_2", "PoseOverride", "LightParts", "Lamp",
                                 "Glow", "AttachPoint"])
        self.assertEqual(nodes_of(it)["LightParts"]["showWhen"], "Light")
        self.assertEqual(nodes_of(it)["Lamp"]["light"], {"type": "spot", "color": [4.5, 4.5, 4.5], "intensity": 0.5,
                                                         "range": 120, "spotAngle": 40, "shadows": False})
        self.assertEqual(nodes_of(it)["Glow"]["primitive"], "sphere")
        self.assertEqual(len(nodes_of(it)["Glow"]["materials"]), 1)
        self.assertNotIn("mesh", nodes_of(it)["Body"])
        self.assertEqual(it["toggles"][0]["name"], "Light")
        self.assertFalse(it["toggles"][0]["on"])
        nodes = {n["name"]: n for n in it["nodes"]}
        self.assertEqual(nodes["_Sensor"]["role"], "mountTrigger")
        self.assertNotIn("surface", nodes["_Sensor"]["colliders"][0])
        self.assertEqual(nodes["Cube"]["colliders"][0]["surface"], "MildSteel_10mm")
        self.assertEqual(nodes["Cube_2"]["colliders"][0]["shape"], "capsule")
        self.assertEqual(nodes["Cube_2"]["parent"], "Phys")
        self.assertEqual(nodes["AttachPoint"]["role"], "attachPoint")
        self.assertEqual((it["mass"], it["drag"], it["angularDrag"]), (0.2, 0.1, 0.05))
        self.assertEqual(it["attachment"]["kind"], "laserlight")
        self.assertEqual(it["attachment"]["mounts"], ["extref://footlong.base/1913Rail"])
        self.assertEqual(it["grab"]["points"][0]["copyFrom"], "Laser_Nstar")
        self.assertEqual(it["grab"]["points"][0]["pos"], [0.0, 0.03, -0.03])
        self.assertEqual(it["vendo"]["folders"], ["item:Laser_Nstar", "game:Attachments"])
        work = "\n".join(it.pop("_notes"))
        it.pop("_first", None)
        it.pop("_related", None)
        self.assertEqual([s["class"] for s in it.pop("_scripts")], ["SomeLibraryThing"])
        for want in ("built-in Plane mesh has no counterpart", "SomeLibraryThing (Library.mm.dll)", "secondary button",
                     "both ways round"):
            self.assertIn(want, work)
        # the item, written alone, passes the package check
        cv.writer.add_item(it)
        doc = cv.writer.write()
        p, skipped = I.check_doc(doc, d)
        self.assertEqual((p, skipped), ([], {}))

    def test_unknown_mount_becomes_a_prop_and_no_copy_means_no_grab_point(self):
        d = _support.tmpdir(self)
        cv = self.converter(d, defaults={})
        lv, root = flashlight_like()
        lv.fields(lv.script(root, "FVRFireArmAttachment"))["Type"] = 2        # the first game's suppressor mount
        it, _ = cv.item(lv, root, {"source": "s", "prefab": "Light"})
        self.assertEqual(it["kind"], "prop")
        self.assertEqual([n for n in it["nodes"] if n.get("role")], [])
        self.assertEqual(it["grab"]["points"], [])
        work = "\n".join(it.pop("_notes"))
        it.pop("_first", None)
        it.pop("_related", None)
        self.assertIn("Suppressor has no counterpart", work)
        self.assertIn("grab.copyFrom", work)

    def test_laser_and_other_interfaces_are_named_with_what_to_add(self):
        """a laser (the interface names one in LL) and an interface the converter does not read: each named in a note
        with the TubeKit part the mod maker adds in Unity"""
        d = _support.tmpdir(self)
        cv = self.converter(d)
        lv, root = flashlight_like()
        iface = lv.find("_Interface")[0]
        lv.fields(lv.script(iface, "LaserLightAttachment"))["LL"] = pptr(lv.find("Lamp")[0])
        it, _ = cv.item(lv, root, {"source": "s", "prefab": "Light"})
        work = "\n".join(it["_notes"])
        self.assertIn("its laser is not converted: add a TubeKit Laser to the part it shines from", work)
        self.assertNotIn("secondary button", work)
        lv, root = flashlight_like()
        iface = lv.find("_Interface")[0]
        f = lv.fields(lv.script(iface, "LaserLightAttachment"))
        for k in ("Light", "LightParts", "LL"):
            f.pop(k)
        it, _ = cv.item(lv, root, {"source": "s", "prefab": "Light"})
        work = "\n".join(it["_notes"])
        self.assertIn("its attachment interface LaserLightAttachment is not converted: for a sight, add a TubeKit Reflex Sight or a "
                      "TubeKit Scope to its lens, and for a laser, a TubeKit Laser to the part it shines from", work)
        self.assertNotIn("its laser is not converted", work)

    def test_a_magazine_asked_for_as_a_round_is_not_written(self):
        d = _support.tmpdir(self)
        cv = self.converter(d)
        b = _support.Prefabs()
        root = b.go("Mag", asset="assets/mag.prefab")
        b.script(root, "FVRFireArmMagazine", {"MagazineType": 3, "m_capacity": 30, "ObjectWrapper": pptr(0), "SpawnLockable": 1})
        it, why = cv.item(L.Level(b.finish()), root, {"source": "s", "prefab": "Mag", "kind": "round"})
        self.assertIsNone(it)
        self.assertIn("it is a magazine", why)

    def test_origin_of_a_conversion(self):
        d = _support.tmpdir(self)
        rc = R.parse({"format": "tubekit.recipe", "version": 1, "sources": [
            {"id": "a", "files": ["x"], "own": True}, {"id": "b", "h3vr": "h3vr_Data/x", "own": False}],
            "items": [{"source": "a", "prefab": "P"}, {"source": "b", "prefab": "Q"}]}, d, "t.json")
        self.assertFalse(rc.shippable)
        rec = O.record([dict(id=s.id, kind=s.kind, own=s.own, what=s.what()) for s in rc.used_sources()])
        self.assertFalse(rec["shippable"])
        self.assertIn("H3VR, h3vr_Data/x", rec["reason"])


class ReferenceValidatorTest(unittest.TestCase):
    """the Items module's reference validator on a package this converter wrote, when it is in the repository"""

    def test_reference_validator_agrees(self):
        ref = os.path.join(_support.ROOT, "tests", "items", "itempkg.py")
        if not os.path.isfile(ref) and not os.path.isfile(os.path.join(_support.PY, "tubekit_py", "itempkg.py")):
            self.skipTest("the Items module's reference validator (tests\\items\\itempkg.py) is not there yet")
        d = _support.tmpdir(self)
        sample_package(d)
        self.assertEqual(I.reference_check(d), [])


class VerifyCampaignFolder(unittest.TestCase):
    """verify as tubekit.py package runs it (no manifest needed) on a folder of a campaigns.json and no item package"""

    def folder(self, doc):
        from tubekit_py import cache
        d = _support.tmpdir(self)
        if doc is not None:
            with open(os.path.join(d, "campaigns.json"), "w", encoding="utf-8") as f:
                json.dump(doc, f)
        return cache.verify(d, log=lambda *_: None, need_manifest=False)

    def campaign(self, stages):
        return {"format": "tubekit.campaigns", "version": 1, "campaigns": [
            {"id": "Short", "name": "Short", "loadouts": [{"game": "FLoadout_0_Scavenger"}], "stages": stages}]}

    def test_good_file(self):
        self.assertEqual(self.folder(self.campaign([{"level": "FLevel_Bunker4_Habs"}])), [])

    def test_file_with_a_mistake(self):
        self.assertEqual(self.folder(self.campaign([])), ["campaigns.json: campaign Short: stages is empty."])

    def test_file_not_read(self):
        p = self.folder({"format": "other", "version": 1, "campaigns": []})
        self.assertEqual(len(p), 1)
        self.assertTrue(p[0].startswith("campaigns.json: "), p)

    def test_empty_folder(self):
        self.assertEqual(self.folder(None), ["the folder holds no items.json, campaigns.json, or manifest.json, so it "
                                             "is not an item package, a campaign folder, or a converted folder"])

    def test_converter_folder_still_needs_its_manifest(self):
        from tubekit_py import cache
        d = _support.tmpdir(self)
        with open(os.path.join(d, "campaigns.json"), "w", encoding="utf-8") as f:
            json.dump(self.campaign([{"level": "FLevel_Bunker4_Habs"}]), f)
        self.assertIn("manifest.json is missing", cache.verify(d, log=lambda *_: None))


if __name__ == "__main__":
    unittest.main()
