"""The template sheets' offline tests (docs\\TEMPLATE_SHEET.md). Nothing here runs the game or Unity.

    python tests\\sheets\\test_sheets.py

- The Python reader (python\\tubekit_py\\sheet.py) on the hand-written sample sheets in tests\\sheets\\vectors (made-up
  numbers, nothing of the game) and on broken copies of them, each with the path of its mistake.
- The JSON schema (docs\\schemas\\tubekit.template.v1.json) is valid JSON and names the reader's choices, and the
  format page's example reads.
- With TUBEKIT_RETUBED set to a RETUBED folder: the Unity package's reader (Editor\\Model\\TemplateSheet.cs with the
  shared JSON reader) and the game side's writer (src\\Testing\\Backend\\TemplateSheetFile.cs), compiled with
  tests\\sheets\\SheetHarness.cs on RETUBED's .NET:
  - both readers read every vector and broken copy alike: the same values, the same mistake with the same text,
  - what the writer writes reads in both readers alike, with escaped text, nulls for numbers it has not, and the
    run file the command reads.
"""
import copy
import glob
import json
import os
import shutil
import struct
import subprocess
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
VECTORS = os.path.join(HERE, "vectors")
PACKAGE = os.path.join(ROOT, "unity", "com.retubed.tubekit")
sys.path.insert(0, os.path.join(ROOT, "python"))
sys.path.insert(0, os.path.join(ROOT, "tools"))
from tubekit_py import sheet  # noqa: E402


def vector_files():
    return sorted(glob.glob(os.path.join(VECTORS, "*" + sheet.SUFFIX)))


def load(name):
    with open(os.path.join(VECTORS, name + sheet.SUFFIX), encoding="utf-8") as f:
        return json.load(f)


# ---- the digest: the same text as SheetHarness.cs's -----------------------------------------------------------------
def f32(x):
    return struct.unpack("<f", struct.pack("<f", x))[0]


def d(x):
    if x is None:
        return "null"
    v = round(x, 5)
    return "0" if v == 0 else ("%.5f" % v).rstrip("0").rstrip(".")


def n(x):
    return d(f32(x))


def v(a):
    return "(" + " ".join(n(x) for x in a) + ")"


def t(s):
    return "-" if s is None else s


def b(x):
    return "1" if x else "0"


def lst(a):
    return "[" + " ".join(a) + "]"


def box(x):
    return "-" if x is None else "box " + v(x["center"]) + " " + v(x["size"])


def place(p):
    return "-" if p is None else "place " + v(p["pos"]) + " " + v(p["rot"])


def digest(s):
    out = [f"sheet {s['version']} {s['minReader']} {s['id']} {s['contentId']} {s['kind']} {s['name']} {t(s['tubekit'])} "
           f"{t(s['retubed'])} {t(s['game'])} {t(s['unity'])} {t(s['written'])}"]
    for o in s["objects"]:
        out.append(f"object {o['path']}|{o['name']}|{t(o['parent'])} {v(o['pos'])} {v(o['rot'])} {v(o['scale'])} "
                   f"{b(o['active'])}{b(o['drawn'])}{b(o['byName'])} {box(o['box'])}")
        for c in o["colliders"]:
            out.append(f"collider {c['shape']} {v(c['center'])} {'-' if c['size'] is None else v(c['size'])} {n(c['radius'])} "
                       f"{n(c['height'])} {c['axis']} {box(c['box'])} {b(c['convex'])}{b(c['trigger'])}{b(c['enabled'])}")
    out += [f"role {k} {p}" for k, p in s["roles"].items()]
    out += [f"point {k} {t(p['path'])} {v(p['pos'])} {v(p['rot'])} {b(p['bindable'])}" for k, p in s["points"].items()]
    out += [f"value {k} {d(x)}" for k, x in s["values"].items()]
    f = s["firearm"]
    if f is not None:
        out.append(f"firearm {t(f['class'])} {t(f['action'])} {t(f['kind'])} {lst(f['fireModes'])} {lst(f['calibers'])} {lst(f['fits'])} "
                   f"{lst(f['actionMoves'])} {lst(f['muzzleMoves'])} {'-' if f['muzzleMounts'] is None else lst(f['muzzleMounts'])} "
                   f"{'-' if f['hands'] is None else ','.join(k + '=' + x for k, x in f['hands'].items())}")
        if f["motions"] is None:
            out.append("motions -")
        else:
            for role, ms in f["motions"].items():
                out.append(f"motions {role} {len(ms)}")
                out += [f"motion {m['path']}|{m['type']} {v(m['end'])} {b(m['additive'])} "
                        + " ".join(f"{n(k['at'])}={v(k['move'])}" for k in m["keys"])
                        + " positions " + ("-" if m["positions"] is None else ",".join(m["positions"])) for m in ms]
    m = s["magazine"]
    if m is not None:
        out.append(f"magazine {t(m['fit'])} {lst(m['calibers'])} {t(m['container'])} {t(m['arrangement'])} {m['containers']} "
                   f"{place(m['topRound'])} {place(m['perRound'])} {t(m['follower'])} {t(m['spring'])} {lst(m['shownRounds'])}")
        out += [f"stack {i} " + " ".join(place(p) for p in st) for i, st in enumerate(m["stacks"])]
        c = m["column"]
        if c is not None:
            out.append(f"column {n(c['spacing'])} {v(c['axis'])} {v(c['curveAxis'])} {n(c['curvature'])} {n(c['straight'])} "
                       f"{b(c['roundLength'])} {n(c['doubleAngle'])} {b(c['startSide'])} {c['straightRounds']} {c['blendRounds']} "
                       f"{c['capacity']} {c['visibleRounds']} {b(c['followerMoves'])} {place(c['followerRest'])} "
                       f"{place(c['followerParent'])} {n(c['followerOffset'])} {place(c['followerPose'])} "
                       f"{b(c['followerByLastRound'])} {c['dummies']} {c['dummyStart']}")
    r = s["round"]
    if r is not None:
        out.append(f"round {t(r['caliber'])} {t(r['projectile'])} {lst(r['live'])} {lst(r['spent'])} {box(r['liveBox'])} "
                   f"{box(r['spentBox'])} {d(r['pressurePSI'])} {d(r['recoilMultiplier'])} {d(r['damageMultiplier'])} "
                   f"{d(r['dragMultiplier'])}")
    me = s.get("melee")
    if me is not None:
        out.append(f"melee {lst(me['grabPoints'])} {b(me['gripOnRoot'])} " + " ".join(lst(x) for x in me["blunts"]))
        out += [f"blade {x['index']} {t(x['path'])} {v(x['pos'])} {v(x['rot'])} {d(x['length'])} {d(x['width'])} {d(x['sharpness'])} "
                f"{b(x['point'])} {lst(x['colliders'])}" for x in me["blades"]]
    md = s.get("muzzleDevice")
    if md is not None:
        out.append(f"muzzleDevice {lst(md['mountTypes'])} {d(md['bore'])} {lst(md['mounts'])} {b(md['suppressed'])}")
    out += [f"sound {x['path']}|{x['component']}|{x['field']}|{x['kind']}|{x['profile']} "
            + " ".join(f"{k}={e}" for k, e in x["events"].items()) for x in s["sounds"]]
    out += ["problem " + p for p in s["problems"]]
    return out


# ---- broken copies: (name, base vector, change, the mistake's path) --------------------------------------------------
def _set(path, value):
    def f(doc):
        o = doc
        for k in path[:-1]:
            o = o[k]
        o[path[-1]] = value
    return f


def _drop(path):
    def f(doc):
        o = doc
        for k in path[:-1]:
            o = o[k]
        del o[path[-1]]
    return f


BROKEN = [
    ("not_object", "SampleRound", lambda doc: doc.clear() or doc.update({"x": 1}), "format"),
    ("format", "SampleRound", _set(["format"], "tubekit.items"), "format"),
    ("version_zero", "SampleRound", _set(["version"], 0), "version"),
    ("version_text", "SampleRound", _set(["version"], "1"), "version"),
    ("min_reader", "SampleRound", _set(["minReader"], 2), "minReader"),
    ("min_reader_bad", "SampleRound", _set(["minReader"], 1.5), "minReader"),
    ("no_id", "SampleRound", _drop(["id"]), "id"),
    ("empty_content_id", "SampleRound", _set(["contentId"], ""), "contentId"),
    ("kind", "SampleRound", _set(["kind"], "prop"), "kind"),
    ("name_number", "SampleRound", _set(["name"], 5), "name"),
    ("game_number", "SampleRound", _set(["game"], 5), "game"),
    ("no_objects", "SampleRound", _set(["objects"], []), "objects"),
    ("object_list", "SampleRound", _set(["objects", 1], []), "objects[1]"),
    ("object_name", "SampleRound", _drop(["objects", 1, "name"]), "objects[1].name"),
    ("root_path", "SampleRound", _set(["objects", 0, "path"], "Root"), "objects[0].path"),
    ("empty_path", "SampleRound", _set(["objects", 2, "path"], ""), "objects[2].path"),
    ("path_twice", "SampleRound", _set(["objects", 2, "path"], "Bullet_Live"), "objects[2].path"),
    ("root_parent", "SampleRound", _set(["objects", 0, "parent"], "x"), "objects[0].parent"),
    ("parent_later", "SampleRound", _set(["objects", 1, "parent"], "Case_Live"), "objects[1].parent"),
    ("parent_missing", "SampleRound", _drop(["objects", 1, "parent"]), "objects[1].parent"),
    ("pos", "SampleRound", _set(["objects", 1, "pos"], [0, 0]), "objects[1].pos"),
    ("rot_length", "SampleRound", _set(["objects", 1, "rot"], [0, 0, 0, 2]), "objects[1].rot"),
    ("scale_bool", "SampleRound", _set(["objects", 1, "scale"], [1, True, 1]), "objects[1].scale"),
    ("drawn", "SampleRound", _set(["objects", 1, "drawn"], "yes"), "objects[1].drawn"),
    ("box_list", "SampleRound", _set(["objects", 1, "box"], []), "objects[1].box"),
    ("box_center", "SampleRound", _drop(["objects", 1, "box", "center"]), "objects[1].box.center"),
    ("box_size", "SampleRound", _set(["objects", 1, "box", "size"], [0, -1, 0]), "objects[1].box.size"),
    ("colliders", "SampleRound", _set(["objects", 2, "colliders"], {}), "objects[2].colliders"),
    ("collider_list", "SampleRound", _set(["objects", 2, "colliders", 0], 3), "objects[2].colliders[0]"),
    ("collider_shape", "SampleRound", _set(["objects", 2, "colliders", 0, "shape"], "cylinder"), "objects[2].colliders[0].shape"),
    ("collider_axis", "SampleRound", _set(["objects", 2, "colliders", 0, "axis"], 3), "objects[2].colliders[0].axis"),
    ("collider_height", "SampleRound", _drop(["objects", 2, "colliders", 0, "height"]), "objects[2].colliders[0].height"),
    ("collider_radius", "SamplePistol", _set(["objects", 12, "colliders", 2, "radius"], -1), "objects[12].colliders[2].radius"),
    ("collider_size", "SamplePistol", _drop(["objects", 12, "colliders", 0, "size"]), "objects[12].colliders[0].size"),
    ("collider_mesh_box", "SamplePistol", _set(["objects", 12, "colliders", 3, "box"], 1), "objects[12].colliders[3].box"),
    ("collider_trigger", "SamplePistol", _set(["objects", 9, "colliders", 0, "trigger"], 1), "objects[9].colliders[0].trigger"),
    ("roles", "SamplePistol", _set(["roles"], []), "roles"),
    ("role_unknown_object", "SamplePistol", _set(["roles", "slide"], "Nope"), "roles.slide"),
    ("points", "SamplePistol", _set(["points"], "x"), "points"),
    ("point_list", "SamplePistol", _set(["points", "muzzle"], [0, 0, 0]), "points.muzzle"),
    ("point_path", "SamplePistol", _set(["points", "muzzle", "path"], "Nope"), "points.muzzle.path"),
    ("point_pos", "SamplePistol", _drop(["points", "muzzle", "pos"]), "points.muzzle.pos"),
    ("point_rot", "SamplePistol", _set(["points", "well", "rot"], [1, 1, 0, 0]), "points.well.rot"),
    ("point_bindable", "SamplePistol", _set(["points", "well", "bindable"], "no"), "points.well.bindable"),
    ("values", "SamplePistol", _set(["values"], [1]), "values"),
    ("value_text", "SamplePistol", _set(["values", "mass"], "0.7"), "values.mass"),
    ("no_section", "SamplePistol", _drop(["firearm"]), "firearm"),
    ("section_list", "SampleRound", _set(["round"], []), "round"),
    ("device_types", "SampleHider", _set(["muzzleDevice", "mountTypes"], "x"), "muzzleDevice.mountTypes"),
    ("device_bore", "SampleHider", _set(["muzzleDevice", "bore"], "5.56"), "muzzleDevice.bore"),
    ("device_suppressed", "SampleHider", _set(["muzzleDevice", "suppressed"], 0), "muzzleDevice.suppressed"),
    ("melee_blades", "SampleKnife", _set(["melee", "blades"], {}), "melee.blades"),
    ("melee_blade", "SampleKnife", _set(["melee", "blades", 0], 3), "melee.blades[0]"),
    ("melee_index", "SampleKnife", _set(["melee", "blades", 0, "index"], -1), "melee.blades[0].index"),
    ("melee_path", "SampleKnife", _set(["melee", "blades", 0, "path"], "Nope"), "melee.blades[0].path"),
    ("melee_rot", "SampleKnife", _set(["melee", "blades", 0, "rot"], [0, 0, 0, 2]), "melee.blades[0].rot"),
    ("melee_length", "SampleKnife", _set(["melee", "blades", 0, "length"], "long"), "melee.blades[0].length"),
    ("melee_point", "SampleKnife", _set(["melee", "blades", 0, "point"], 1), "melee.blades[0].point"),
    ("melee_colliders", "SampleKnife", _set(["melee", "blades", 0, "colliders"], ["Nope"]), "melee.blades[0].colliders"),
    ("melee_grabs", "SampleKnife", _set(["melee", "grabPoints"], "grabPt"), "melee.grabPoints"),
    ("melee_root", "SampleKnife", _set(["melee", "gripOnRoot"], "no"), "melee.gripOnRoot"),
    ("melee_blunts", "SampleKnife", _set(["melee", "blunts"], {}), "melee.blunts"),
    ("melee_blunt", "SampleKnife", _set(["melee", "blunts", 0], ["Nope"]), "melee.blunts[0]"),
    ("fire_modes", "SamplePistol", _set(["firearm", "fireModes"], ["Safe", 1]), "firearm.fireModes"),
    ("gun_class", "SamplePistol", _set(["firearm", "class"], 1), "firearm.class"),
    ("gun_kind", "SampleBoltRifle", _set(["firearm", "kind"], 2), "firearm.kind"),
    ("action_moves", "SamplePistol", _set(["firearm", "actionMoves"], ["Slide", "Nope"]), "firearm.actionMoves"),
    ("muzzle_moves", "SamplePistol", _set(["firearm", "muzzleMoves"], "_Muzzle"), "firearm.muzzleMoves"),
    ("muzzle_mounts", "SamplePistol", _set(["firearm", "muzzleMounts"], "MuzzleThreaded_Narrow"), "firearm.muzzleMounts"),
    ("hands_list", "SamplePistol", _set(["firearm", "hands"], ["right"]), "firearm.hands"),
    ("hands_word", "SamplePistol", _set(["firearm", "hands", "safety"], "thumb"), "firearm.hands.safety"),
    ("mag_containers", "SampleMagazine", _set(["magazine", "containers"], -1), "magazine.containers"),
    ("mag_top", "SampleMagazine", _set(["magazine", "topRound"], [0, 0, 0]), "magazine.topRound"),
    ("mag_top_pos", "SampleMagazine", _drop(["magazine", "topRound", "pos"]), "magazine.topRound.pos"),
    ("mag_per_rot", "SampleMagazine", _set(["magazine", "perRound", "rot"], [0, 0, 0]), "magazine.perRound.rot"),
    ("mag_follower", "SampleMagazine", _set(["magazine", "follower"], "Nope"), "magazine.follower"),
    ("mag_calibers", "SampleMagazine", _set(["magazine", "calibers"], "x"), "magazine.calibers"),
    ("mag_shown", "SampleMagazine", _set(["magazine", "shownRounds"], ["Nope"]), "magazine.shownRounds"),
    ("mag_stacks", "SampleMagazine", _set(["magazine", "stacks"], {}), "magazine.stacks"),
    ("mag_stack", "SampleMagazine", _set(["magazine", "stacks", 0], "x"), "magazine.stacks[0]"),
    ("mag_stack_place", "SampleMagazine", _set(["magazine", "stacks", 1, 0], None), "magazine.stacks[1][0]"),
    ("mag_stack_pos", "SampleMagazine", _drop(["magazine", "stacks", 0, 2, "pos"]), "magazine.stacks[0][2].pos"),
    ("mag_column", "SampleMagazine", _set(["magazine", "column"], [1]), "magazine.column"),
    ("mag_column_spacing", "SampleMagazine", _set(["magazine", "column", "spacing"], "0.01"), "magazine.column.spacing"),
    ("mag_column_axis", "SampleMagazine", _set(["magazine", "column", "axis"], [0, -1]), "magazine.column.axis"),
    ("mag_column_side", "SampleMagazine", _set(["magazine", "column", "startSide"], 1), "magazine.column.startSide"),
    ("mag_column_blend", "SampleMagazine", _set(["magazine", "column", "blendRounds"], 1.5), "magazine.column.blendRounds"),
    ("mag_column_dummies", "SampleMagazine", _set(["magazine", "column", "dummies"], -1), "magazine.column.dummies"),
    ("mag_column_rest", "SampleMagazine", _set(["magazine", "column", "followerRest"], [0, 0, 0]), "magazine.column.followerRest"),
    ("mag_column_pose_rot", "SampleMagazine", _set(["magazine", "column", "followerPose"], {"pos": [0, 0, 0], "rot": [0, 0, 1, 1]}), "magazine.column.followerPose.rot"),
    ("round_live", "SampleRound", _set(["round", "live"], ["Nope"]), "round.live"),
    ("round_spent", "SampleRound", _set(["round", "spent"], "Case_Spent"), "round.spent"),
    ("round_box", "SampleRound", _set(["round", "liveBox", "size"], [1, 1]), "round.liveBox.size"),
    ("round_pressure", "SampleRound", _set(["round", "pressurePSI"], True), "round.pressurePSI"),
    ("problems", "SampleRound", _set(["problems"], [1]), "problems"),
    ("sounds", "SamplePistol", _set(["sounds"], {}), "sounds"),
    ("sound_list", "SamplePistol", _set(["sounds", 0], "x"), "sounds[0]"),
    ("sound_path", "SamplePistol", _set(["sounds", 1, "path"], "Nope"), "sounds[1].path"),
    ("sound_kind", "SamplePistol", _set(["sounds", 0, "kind"], 3), "sounds[0].kind"),
    ("sound_profile", "SampleMagazine", _drop(["sounds", 0, "profile"]), "sounds[0].profile"),
    ("sound_events", "SamplePistol", _set(["sounds", 0, "events"], []), "sounds[0].events"),
    ("sound_event", "SamplePistol", _set(["sounds", 0, "events", "shots"], ""), "sounds[0].events.shots"),
    ("motions", "SamplePistol", _set(["firearm", "motions"], []), "firearm.motions"),
    ("motion_list", "SamplePistol", _set(["firearm", "motions", "trigger"], {}), "firearm.motions.trigger"),
    ("motion_item", "SamplePistol", _set(["firearm", "motions", "trigger", 1], "x"), "firearm.motions.trigger[1]"),
    ("motion_path", "SamplePistol", _set(["firearm", "motions", "trigger", 0, "path"], "Nope"), "firearm.motions.trigger[0].path"),
    ("motion_type", "SamplePistol", _set(["firearm", "motions", "trigger", 0, "type"], "Rotation"), "firearm.motions.trigger[0].type"),
    ("motion_end", "SamplePistol", _drop(["firearm", "motions", "trigger", 1, "end"]), "firearm.motions.trigger[1].end"),
    ("motion_keys", "SamplePistol", _set(["firearm", "motions", "trigger", 0, "keys"], {}), "firearm.motions.trigger[0].keys"),
    ("motion_key", "SamplePistol", _set(["firearm", "motions", "trigger", 0, "keys", 0], 0.5), "firearm.motions.trigger[0].keys[0]"),
    ("motion_key_at", "SamplePistol", _set(["firearm", "motions", "trigger", 0, "keys", 0, "at"], 1.5), "firearm.motions.trigger[0].keys[0].at"),
    ("motion_key_move", "SamplePistol", _set(["firearm", "motions", "trigger", 0, "keys", 0, "move"], [1, 0]), "firearm.motions.trigger[0].keys[0].move"),
    ("motion_additive", "SamplePistol", _set(["firearm", "motions", "trigger", 1, "additive"], 0), "firearm.motions.trigger[1].additive"),
    ("motion_positions", "SamplePistol", _set(["firearm", "motions", "trigger", 0, "positions"], "rest"), "firearm.motions.trigger[0].positions"),
    ("motion_one_position", "SamplePistol", _set(["firearm", "motions", "trigger", 0, "positions"], ["rest"]), "firearm.motions.trigger[0].positions"),
    ("motion_position", "SamplePistol", _set(["firearm", "motions", "trigger", 0, "positions", 1], 1), "firearm.motions.trigger[0].positions[1]"),
]

# text as it is: what a strict reader refuses as JSON (both readers say "json"), and JSON that is not an object
RAW = [
    ("dup_key", '{"format": "tubekit.template", "format": "tubekit.template"}', "json"),
    ("trailing_comma", '{"format": "tubekit.template",}', "json"),
    ("nan", '{"version": NaN}', "json"),
    ("infinite", '{"version": 1e999}', "json"),
    ("two_values", '{} {}', "json"),
    ("cut", '{"format": "tubekit.tem', "json"),
    ("top_list", '[1]', "top"),
]

# changes that still read: fields a reader does not know, and every default
STILL_OK = [
    ("unknown_fields", "SamplePistol", lambda doc: doc.update({"later": {"x": 1}, "round": "ignored for a gun"})),
    ("unknown_role_name", "SamplePistol", _set(["roles", "laterRole"], "Slide")),
    ("whole_float", "SampleRound", _set(["version"], 1.0)),
    ("no_header", "SampleRound", lambda doc: [doc.pop(k, None) for k in ("name", "tubekit", "retubed", "game", "unity", "written")]),
    ("bare_sections", "SampleMagazine", lambda doc: doc.update({"magazine": {}, "roles": None, "points": None, "values": None, "problems": None})),
    ("bare_column", "SampleMagazine", _set(["magazine", "column"], {})),
    ("no_column", "SampleMagazine", _drop(["magazine", "column"])),
    ("bare_motion", "SamplePistol", _set(["firearm", "motions", "trigger", 1], {"path": "Trigger", "type": "scale", "end": [1, 1, 1]})),
    ("no_motions", "SamplePistol", _set(["firearm", "motions"], None)),
]


def broken_cases(tmp):
    """the broken copies written into tmp -> [(file, the mistake's path)]"""
    out = []
    for name, base, change, path in BROKEN:
        doc = copy.deepcopy(load(base))
        change(doc)
        p = os.path.join(tmp, "broken_" + name + sheet.SUFFIX)
        with open(p, "w", encoding="utf-8") as f:
            json.dump(doc, f)
        out.append((p, path))
    for name, text, path in RAW:
        p = os.path.join(tmp, "raw_" + name + sheet.SUFFIX)
        with open(p, "w", encoding="utf-8") as f:
            f.write(text)
        out.append((p, path))
    return out


def ok_cases(tmp):
    out = list(vector_files())
    for name, base, change in STILL_OK:
        doc = copy.deepcopy(load(base))
        change(doc)
        p = os.path.join(tmp, "ok_" + name + sheet.SUFFIX)
        with open(p, "w", encoding="utf-8") as f:
            json.dump(doc, f)
        out.append(p)
    return out


class PythonReader(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.mkdtemp(prefix="tk_sheets_")
        self.addCleanup(shutil.rmtree, self.tmp, True)

    def test_vectors(self):
        files = vector_files()
        self.assertEqual([os.path.basename(f) for f in files],
                         ["SampleBoltRifle.template.json", "SampleHider.template.json", "SampleKnife.template.json", "SampleMagazine.template.json",
                          "SamplePistol.template.json", "SampleRound.template.json"])
        files = {os.path.basename(f)[:-len(sheet.SUFFIX)]: f for f in files}
        knife = sheet.read_file(files["SampleKnife"])["sheet"]
        self.assertEqual((knife["kind"], [b["path"] for b in knife["melee"]["blades"]], knife["melee"]["blunts"]), ("melee", ["blade"], [["colliders/Cube"]]))
        self.assertEqual(knife["points"]["grip"]["path"], "grabPt")
        for p in files.values():
            with self.subTest(os.path.basename(p)):
                r = sheet.read_file(p)
                self.assertIsNone(r["error"], r["error"])
        bolt = sheet.read_file(files["SampleBoltRifle"])["sheet"]
        self.assertEqual((bolt["firearm"]["class"], bolt["firearm"]["kind"]), ("BoltActionFirearm", "boltAction"))
        self.assertEqual(bolt["roles"]["boltHandle"], "Bolt/Handle")
        self.assertIn(bolt["firearm"]["kind"], sheet.GUN_KINDS)
        gun = sheet.read_file(files["SamplePistol"])["sheet"]
        self.assertEqual(sheet.role_of(gun, "Slide"), ["slide"])
        self.assertEqual(sheet.role_of(gun, ""), ["frame"])
        self.assertEqual([k for k, p in gun["points"].items() if p["bindable"]], ["muzzle", "action", "mainGrip", "rail:_TopRail"])
        self.assertEqual(gun["objects"][14]["path"], "_Phys/Slide#2")
        self.assertEqual(gun["objects"][12]["colliders"][3]["box"], {"center": [0, 0, 0], "size": [0.02, 0.02, 0.02]})
        # the sound sets a gun names, and the sound of each of their fields (an ID in braces when the game had no name)
        self.assertEqual([(x["kind"], x["field"]) for x in gun["sounds"]],
                         [("AudioProfileGunShot", "audio_shot"), ("AudioProfileGunReceiver", "bolts[0].boltAudio"),
                          ("AudioProfileGunSelector", "safety._audio")])
        self.assertEqual(gun["sounds"][1]["events"]["boltSlideHitBoltCatch"], "{01234567-89ab-cdef-0123-456789abcdef}")
        self.assertEqual(bolt["sounds"], [])                   # a sheet of an older TubeKit has none
        # how the trigger moves: a turn with a point in between, and a part under it that slides
        trig = gun["firearm"]["motions"]["trigger"]
        self.assertEqual([(m["path"], m["type"]) for m in trig], [("Trigger", "rotation"), ("Trigger/Safety", "linear")])
        self.assertEqual((trig[0]["end"], trig[0]["keys"], trig[1]["keys"], trig[1]["additive"]),
                         ([20, 0, 0], [{"at": 0.25, "move": [2, 0, 0]}], [], False))
        # the names of the positions, and a motion that names none
        self.assertEqual((trig[0]["positions"], trig[1]["positions"]), (["rest", "pulled"], None))
        self.assertEqual(gun["firearm"]["motions"]["safety"][0]["positions"], ["safe", "fire"])
        self.assertIsNone(bolt["firearm"]["motions"])          # a sheet of an older TubeKit has none
        # which hand may work each control the template has, and none in a sheet of TubeKit 1.1 or older
        self.assertEqual(gun["firearm"]["hands"], {"magazineRelease": "both", "slideRelease": "both", "slideLock": "both", "safety": "right"})
        self.assertIsNone(bolt["firearm"]["hands"])
        mag = sheet.read_file(files["SampleMagazine"])["sheet"]
        self.assertEqual(mag["sounds"][0]["events"]["magazineSeatLoaded"], "event:/Example/Magazine/Seat")
        self.assertIsNone(mag["values"]["magazine.stack.curveRadius"])
        col = mag["magazine"]["column"]
        self.assertEqual((col["dummies"], col["blendRounds"], col["followerParent"]), (1, 1, None))
        self.assertEqual(col["followerPose"], {"pos": [0.0, 0.0, 0.0], "rot": [0.0, 0.0, 0.0, 1.0]})
        self.assertEqual(mag["problems"], ["a made-up note: the line separator \u2028 and a tab\t stay text"])
        rnd = sheet.read_file(files["SampleRound"])["sheet"]
        # every default of an object
        self.assertEqual(rnd["objects"][0], {"name": "SampleRound", "path": "", "parent": None, "pos": [0, 0, 0],
                                             "rot": [0, 0, 0, 1], "scale": [1, 1, 1], "active": True, "drawn": False,
                                             "byName": True, "box": None, "colliders": []})
        self.assertEqual(rnd["objects"][2]["colliders"][0]["axis"], 2)
        self.assertEqual((rnd["roles"], rnd["points"], rnd["problems"], rnd["name"], rnd["game"]), ({}, {}, [], "", None))
        self.assertIsNone(rnd["round"]["dragMultiplier"])

    def test_broken(self):
        for p, path in broken_cases(self.tmp):
            with self.subTest(os.path.basename(p)):
                r = sheet.read_file(p)
                self.assertEqual(r["errorPath"], path, r["error"])
                head = "not valid JSON" if path == "json" else path + ": "
                self.assertTrue(r["error"].startswith(head) and r["error"].endswith("."), r["error"])
                self.assertIsNone(r["sheet"])

    def test_still_ok(self):
        for p in ok_cases(self.tmp):
            with self.subTest(os.path.basename(p)):
                self.assertIsNone(sheet.read_file(p)["error"])

    def test_euler(self):
        self.assertEqual(sheet.euler([0, 0, 0, 1]), [0, 0, 0])
        self.assertEqual(sheet.euler([-0.1564345, 0, 0, 0.9876883]), [342.0, 0, 0])
        self.assertEqual(sheet.euler([0, 0.7071068, 0, 0.7071068]), [0, 90.0, 0])
        self.assertEqual(sheet.euler([0, 0, 0.0871557, 0.9961947]), [0, 0, 10.0])
        self.assertEqual(sheet.euler([0.7071068, 0, 0, 0.7071068])[0], 90.0)

    def test_markers(self):
        self.assertTrue(sheet.is_sheet_name("G17Gen3.TEMPLATE.json"))
        self.assertFalse(sheet.is_sheet_name("items.json"))
        p = os.path.join(self.tmp, "x.md")
        with open(p, "w", encoding="utf-8") as f:
            f.write(sheet.MD_MARKER + " a sheet -->\n# x\n")
        self.assertTrue(sheet.is_sheet_page(p))
        with open(p, "w", encoding="utf-8") as f:
            f.write("# a page of the author's own\n")
        self.assertFalse(sheet.is_sheet_page(p))


class Schema(unittest.TestCase):
    def test_schema_names_the_choices(self):
        with open(os.path.join(ROOT, "docs", "schemas", "tubekit.template.v1.json"), encoding="utf-8") as f:
            s = json.load(f)
        self.assertEqual(s["properties"]["format"]["const"], sheet.FORMAT_NAME)
        self.assertEqual(s["properties"]["kind"]["enum"], sheet.KINDS)
        d = s["$defs"]
        self.assertEqual(d["collider"]["properties"]["shape"]["enum"], sheet.SHAPES)
        self.assertEqual(d["motion"]["properties"]["type"]["enum"], sheet.MOTION_TYPES)
        self.assertEqual(s["properties"]["roles"]["propertyNames"]["examples"], sheet.ROLES)
        self.assertEqual(s["properties"]["points"]["propertyNames"]["examples"], sheet.POINTS + ["rail:<name>", "well"])
        self.assertEqual(sorted(s["required"]), sorted(["format", "version", "id", "contentId", "kind", "objects"]))

    def test_doc_example_reads(self):
        with open(os.path.join(ROOT, "docs", "TEMPLATE_SHEET.md"), encoding="utf-8") as f:
            text = f.read()
        start = text.index("```json") + len("```json")
        r = sheet.read(text[start:text.index("```", start)])
        self.assertIsNone(r["error"], r["error"])
        self.assertEqual(r["sheet"]["kind"], "firearm")


def retubed():
    return os.environ.get("TUBEKIT_RETUBED")


@unittest.skipUnless(retubed(), "set TUBEKIT_RETUBED to a RETUBED folder for the C# side")
class CSharp(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        import build
        r = retubed()
        dotnet = os.path.join(r, "app", "dotnet", "dotnet.exe")
        base = os.path.join(os.path.dirname(dotnet), "shared", "Microsoft.NETCore.App")
        ver = sorted(os.listdir(base), key=lambda x: [int(y) if y.isdigit() else 0 for y in x.split(".")])[-1]
        refs = [f for f in sorted(glob.glob(os.path.join(base, ver, "*.dll"))) if build.is_managed(f)]
        cls.work = tempfile.mkdtemp(prefix="tk_sheets_harness_")
        tool = os.path.join(cls.work, "SheetHarness.dll")
        srcs = [os.path.join(HERE, "SheetHarness.cs"), os.path.join(PACKAGE, "Editor", "Shared", "PackageJson.cs"),
                os.path.join(PACKAGE, "Editor", "Model", "TemplateSheet.cs"),
                os.path.join(ROOT, "src", "Testing", "Backend", "TemplateSheetFile.cs")]
        ok, errs, warns, text = build.compile_dll(refs, srcs, tool, build.find_csc(os.path.join(r, "app", "tools", "roslyn")), dotnet,
                                                  extra=["-target:exe", "-langversion:9.0", "-nullable:disable"])
        if not ok:
            raise AssertionError("the harness does not compile:\n" + ("\n".join(errs[:40]) or text))
        cls.warnings = [w for w in warns if "TemplateSheet" in w]
        with open(os.path.join(cls.work, "SheetHarness.runtimeconfig.json"), "w", encoding="utf-8") as f:
            json.dump({"runtimeOptions": {"tfm": "net" + ver.split(".")[0] + ".0", "framework": {"name": "Microsoft.NETCore.App", "version": ver}}}, f)
        cls.env = dict(os.environ, DOTNET_ROOT=os.path.dirname(dotnet), DOTNET_MULTILEVEL_LOOKUP="0", DOTNET_ROLL_FORWARD="Major",
                       DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
        cls.cmd = [dotnet, tool]

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.work, ignore_errors=True)

    def run_tool(self, *args):
        r = subprocess.run(self.cmd + list(args), capture_output=True, encoding="utf-8", errors="replace", env=self.env)
        self.assertEqual(r.returncode, 0, r.stdout + r.stderr)
        return [json.loads(ln) for ln in r.stdout.splitlines() if ln.strip()]

    def test_no_warnings(self):
        self.assertEqual(self.warnings, [])

    def same(self, files):
        for res in self.run_tool("read", *files):
            name = os.path.basename(res["file"])
            with self.subTest(name):
                py = sheet.read_file(res["file"])
                self.assertEqual(res["errorPath"], py["errorPath"], (res["error"], py["error"]))
                if py["errorPath"] != "json":
                    self.assertEqual(res["error"], py["error"])
                self.assertEqual(res["digest"], digest(py["sheet"]) if py["sheet"] else [])

    def test_readers_agree(self):
        tmp = tempfile.mkdtemp(prefix="tk_sheets_cases_", dir=self.work)
        files = ok_cases(tmp)
        broken = broken_cases(tmp)
        self.same(files + [p for p, _ in broken])
        for res in self.run_tool("read", *[p for p, _ in broken]):
            self.assertIsNotNone(res["error"], res["file"])

    def test_writer(self):
        out = os.path.join(self.work, "written")
        res = self.run_tool("write", out)[0]
        self.assertEqual([os.path.basename(f) for f in res["files"]],
                         ["WrittenGun.template.json", "WrittenMag.template.json", "WrittenRound.template.json", "WrittenKnife.template.json",
                          "WrittenHider.template.json"])
        self.assertEqual(res["stems"], ["G17Gen3", "M4A1", "a_b_c", "_", "_"])
        self.assertFalse(res["tmpLeft"])
        self.same(res["files"])
        gun = sheet.read_file(res["files"][0])["sheet"]
        self.assertEqual(gun["name"], 'A "quoted" gun\nwith a line break')
        self.assertEqual(gun["roles"], {"frame": "", "slide": "Slide"})
        self.assertEqual((gun["firearm"]["actionMoves"], gun["firearm"]["muzzleMoves"]), (["Slide", "_Muzzle"], ["_Muzzle"]))
        self.assertEqual(gun["firearm"]["hands"], {"magazineRelease": "right", "slideRelease": "both"})
        self.assertEqual(gun["values"], {"mass": 0.68, "firearm.slideTravel": 0.03, "firearm.recoilFactor": None})
        self.assertEqual([c["shape"] for c in gun["objects"][1]["colliders"]], ["box", "capsule", "sphere", "mesh", "mesh"])
        self.assertIsNone(gun["objects"][1]["colliders"][4]["box"])
        self.assertEqual(gun["points"]["well"], {"path": None, "pos": [0, -0.03, -0.03], "rot": [0, 0, 0, 1], "bindable": False})
        self.assertEqual(gun["problems"], ["the role hammer could not be read (a test: \\ and \u2028)"])
        self.assertEqual(list(gun["firearm"]["motions"]), ["trigger", "hammer", "selector"])
        self.assertEqual(gun["firearm"]["motions"]["trigger"][0]["keys"], [{"at": 0.3, "move": [1.5, 0, 0]}])
        self.assertEqual((gun["firearm"]["motions"]["trigger"][1]["additive"], gun["firearm"]["motions"]["hammer"]), (True, []))
        self.assertEqual((gun["firearm"]["motions"]["trigger"][0]["positions"], gun["firearm"]["motions"]["selector"][0]["positions"]),
                         (["rest", "pulled"], ["safe", "semi", "auto"]))
        with open(res["files"][0], encoding="utf-8") as f:
            text = f.read()
        self.assertIn("\\u2028", text)
        self.assertNotIn("\u2028", text)
        mag = sheet.read_file(res["files"][1])["sheet"]
        self.assertEqual((mag["magazine"]["containers"], mag["magazine"]["spring"]), (2, None))
        self.assertEqual(mag["magazine"]["perRound"], {"pos": [0, -0.001, 0], "rot": [0.043619, 0, 0, 0.999048]})
        self.assertEqual(mag["values"], {"magazine.capacity": 33, "magazine.stack.curveRadius": None})
        self.assertEqual(mag["magazine"]["shownRounds"], ["Follower/Dummy"])
        self.assertEqual(mag["magazine"]["stacks"], [[{"pos": [0, 0.024, -0.013], "rot": [0, 0, 0, 1]},
                                                     {"pos": [0.004, 0.016, -0.013], "rot": [0, 0, 0, 1]}], []])
        col = mag["magazine"]["column"]
        self.assertEqual((col["spacing"], col["curvature"], col["startSide"], col["blendRounds"], col["dummies"], col["dummyStart"]),
                         (0.0099, -2.5, True, 2, 1, 2))
        self.assertEqual((col["followerRest"], col["followerParent"]), ({"pos": [0, 0.02, 0], "rot": [0, 0, 0, 1]}, {"pos": [0, 0.001, 0], "rot": [0, 0, 0, 1]}))
        self.assertEqual((col["roundLength"], col["followerByLastRound"]), (True, True))
        self.assertEqual(col["followerPose"]["rot"], [0.043619, 0, 0, 0.999048])
        rnd = sheet.read_file(res["files"][2])["sheet"]
        self.assertEqual((rnd["tubekit"], rnd["game"], rnd["round"]["pressurePSI"], rnd["round"]["spentBox"]), (None, None, 21664.62, None))
        knife = sheet.read_file(res["files"][3])["sheet"]
        blade = knife["melee"]["blades"][0]
        self.assertEqual((blade["index"], blade["path"], blade["length"], blade["width"], blade["point"], blade["colliders"]),
                         (0, "blade", 0.14, None, True, ["Edge"]))
        self.assertEqual((knife["melee"]["grabPoints"], knife["melee"]["gripOnRoot"], knife["melee"]["blunts"]), (["grabPt"], False, [["Handle"], []]))
        self.assertEqual(knife["values"], {"mass": 0.2, "melee.bluntDamage": 1})
        hider = sheet.read_file(res["files"][4])["sheet"]
        self.assertEqual((hider["muzzleDevice"]["mountTypes"], hider["muzzleDevice"]["bore"], hider["muzzleDevice"]["mounts"], hider["muzzleDevice"]["suppressed"]),
                         (["extref://footlong.base/MountType_SampleThread"], None, ["_QDMount"], True))
        self.assertEqual(hider["points"]["muzzle"]["path"], "_Muzzle")
        from tk import templates as T
        run = T.read_run(os.path.join(out, T.RUN_FILE))
        self.assertEqual([s["id"] for s in run["sheets"]], ["WrittenGun", "WrittenMag", "WrittenRound", "WrittenKnife", "WrittenHider"])
        self.assertEqual(run["problems"], ["Nope: the game has no item Nope. Name a game item's ID as the template"])


if __name__ == "__main__":
    unittest.main()
