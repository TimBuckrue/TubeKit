"""Writes the level file vectors in tests\\levels\\vectors\\: one folder per case with items.json, levels.json, the files
they name, and expected.json (what LevelReader.cs and tubekit_py.levelpkg must make of it). The expectations are
written here by hand, never by either reader.

    python tests\\levels\\make_vectors.py

Each level feature has its own cases in tests\\levels\\features\\<name>\\cases.py (a CASES table as this file's, which
may use level(), top(), FLOOR, and ITEMS from here), written into tests\\levels\\vectors\\<name>\\. They are found by
themselves: no list names them.

Run it after changing a rule or a case, then run tests\\levels\\test_levels.py.
"""
import glob
import importlib.util
import json
import os
import shutil
import struct

HERE = os.path.dirname(os.path.abspath(__file__))
VECTORS = os.path.join(HERE, "vectors")
FEATURES = os.path.join(HERE, "features")
# the newest level file format the readers know (LevelReader.ReaderVersion, levelpkg.READER_VERSION)
READER_VERSION = 2

# items.json beside the levels: two plain materials, one with a missing texture, and one triangle in meshes.bin
ITEMS = {
    "format": "tubekit.items", "version": 1, "producer": "make_vectors",
    "materials": [
        {"id": "Gray", "color": [0.5, 0.5, 0.5]},
        {"id": "Steel", "color": [0.4, 0.4, 0.42], "roughness": 0.3, "metal": 1.0},
        {"id": "Broken", "base": "tex/missing.f45t"},
    ],
    "meshes": [
        {"id": 0, "name": "Tri", "off": 0, "len": 48, "v": 3, "i": 3, "flags": 0, "sub": [[0, 3]], "bounds": [0, 0, 0, 1, 1, 0]},
        {"id": 1, "name": "TwoParts", "off": 48, "len": 48, "v": 3, "i": 6, "flags": 0, "sub": [[0, 3], [3, 3]], "bounds": [0, 0, 0, 1, 1, 0]},
    ],
    "items": [],
}


def mesh_bin():
    tri = struct.pack("<9f", 0, 0, 0, 1, 0, 0, 0, 1, 0) + struct.pack("<3H", 0, 1, 2)
    two = struct.pack("<9f", 0, 0, 0, 1, 0, 0, 0, 1, 0) + struct.pack("<6H", 0, 1, 2, 2, 1, 0)
    return tri.ljust(48, b"\0") + two.ljust(48, b"\0")


FLOOR = {"name": "Floor", "primitive": "cube", "materials": ["Gray"], "pos": [0, -0.5, 0], "scale": [20, 1, 20],
         "colliders": [{"shape": "box", "size": [1, 1, 1]}]}


def level(lid, **over):
    lv = {"id": lid, "name": "Level " + lid, "spawn": {"pos": [0, 0, 0]}, "nodes": [FLOOR]}
    lv.update(over)
    return {k: v for k, v in lv.items() if v is not _DROP}


_DROP = object()


def top(levels, **over):
    t = {"format": "tubekit.levels", "version": 1, "producer": "make_vectors", "levels": levels}
    t.update(over)
    return t


FULL = level(
    "Full", contentId="extref://yourname.yard/Scene/Yard", sceneGuid="00112233445566778899AABBCCDDEEFF",
    name="Shape Yard", description="A yard of shapes.", gridDescription="", picture="levels/Full.png",
    spawn={"pos": [1, 0, 2], "rot": [0, 0.7071068, 0, 0.7071068]}, vendo={"pos": [3, 0, 4]}, drawDistance=800,
    returnToHub=False, sound={"tail": "OutsideForest", "reverb": None, "ambience": "None"},
    sky={"color": [0.4, 0.6, 0.9]}, ambient={"color": [0.5, 0.5, 0.5, 1], "intensity": 1.5},
    fog={"color": [0.7, 0.7, 0.75], "density": 0.01}, surface="Concrete_Solid",
    nodes=[
        FLOOR,
        {"name": "Wall", "parent": 0, "mesh": 1, "materials": ["Gray", "Steel"], "castShadows": True, "surface": "MildSteel_10mm",
         "colliders": [{"shape": "mesh", "mesh": 1}, {"shape": "convexMesh", "mesh": 0}, {"shape": "sphere", "radius": 0.5, "center": [0, 1, 0]},
                       {"shape": "capsule", "radius": 0.2, "height": 1, "axis": 2}]},
        {"name": "Sun", "rot": [0.3826834, 0, 0, 0.9238795], "light": {"type": "directional", "color": [1, 0.95, 0.9], "intensity": 1.2, "range": -5}},
        {"name": "Lamp", "pos": [0, 3, 0], "light": {"type": "point", "range": 8, "intensity": 2}},
        {"name": "Spot", "pos": [2, 3, 0], "light": {"type": "spot", "spotAngle": 60, "innerAngle": 20}},
        {"name": "Empty"},
    ])

CASES = {
    "ok_minimal": {
        "levels": top([level("Yard")]),
        "expected": {"error": None, "levels": ["Yard"], "skipped": [], "warnings": []},
    },
    "ok_full": {
        "levels": top([FULL]),
        "files": {"levels/Full.png": b"\x89PNG\r\n\x1a\n"},
        "expected": {"error": None, "levels": ["Full"], "skipped": [], "warnings": []},
    },
    "warn_picture_missing": {
        "levels": top([level("Pic", picture="levels/Pic.png")]),
        "expected": {"error": None, "levels": ["Pic"], "skipped": [],
                     "warnings": ["Pic: picture: the file levels/Pic.png is missing, so the Hub's panel shows the level without a picture."]},
    },
    "err_format": {
        "levels": top([], format="tubekit.items"),
        "expected": {"error": "levels.json: format: must be \"tubekit.levels\".", "errorPath": "format"},
    },
    "err_min_reader": {
        "levels": top([], minReader=READER_VERSION + 1),
        "expected": {"error": "levels.json: minReader: This level file needs a newer TubeKit (level file format %d)." % (READER_VERSION + 1),
                     "errorPath": "minReader"},
    },
    # format 2: a writer of format 2, and a file that only a reader of format 2 may read
    "ok_format2": {
        "levels": top([level("Yard")], version=2, minReader=2),
        "expected": {"error": None, "levels": ["Yard"], "skipped": [], "warnings": []},
    },
    # a writer newer than the reader: its unknown fields are ignored, and the level reads
    "ok_newer_writer": {
        "levels": top([level("Yard", someFutureField={"a": 1}, nodes=[dict(FLOOR, futureNodeField=[1, 2])])], version=9, futureTop=True),
        "expected": {"error": None, "levels": ["Yard"], "skipped": [], "warnings": []},
    },
    "err_min_reader_zero": {
        "levels": top([], minReader=0),
        "expected": {"error": "levels.json: minReader: must be 1 or more.", "errorPath": "minReader"},
    },
    "err_levels_missing": {
        "levels": {"format": "tubekit.levels", "version": 1},
        "expected": {"error": "levels.json: levels: is required.", "errorPath": "levels"},
    },
    "err_levels_not_list": {
        "levels": top({}),
        "expected": {"error": "levels.json: levels: must be a list.", "errorPath": "levels"},
    },
    "err_version": {
        "levels": top([], version=0),
        "expected": {"error": "levels.json: version: must be 1 or more.", "errorPath": "version"},
    },
    "err_items_broken": {
        "items": {"format": "tubekit.items", "version": 1},
        "levels": top([level("Yard")]),
        "expected": {"error": "levels.json: items: the levels need items.json beside them, read without an error.", "errorPath": "items"},
    },
    "err_json": {
        "raw": b"{\"format\": \"tubekit.levels\",",
        "expected": {"errorPath": "json"},
    },
    "skips": {
        "levels": top([
            level("Good"),
            {"name": "No ID", "spawn": {"pos": [0, 0, 0]}, "nodes": [FLOOR]},
            level("Bad-Id"),
            level("Good", name="Twice"),
            level("NoName", name=_DROP),
            level("EmptyName", name=""),
            level("NoSpawn", spawn=_DROP),
            level("SpawnRot", spawn={"pos": [0, 0, 0], "rot": [0, 0, 0, 2]}),
            level("GuidBad", sceneGuid="xyz"),
            level("GuidIndoor", sceneGuid="9970B863E61673F4CB1A96A8180FDB72"),
            level("ContentBad", contentId="yard"),
            level("NoNodes", nodes=[]),
            level("ParentLater", nodes=[{"name": "A", "parent": 1}, FLOOR]),
            level("MeshUnknown", nodes=[{"mesh": 9, "materials": ["Gray"]}]),
            level("MatUnknown", nodes=[{"primitive": "cube", "materials": ["Glass"]}]),
            level("MatBroken", nodes=[{"primitive": "cube", "materials": ["Broken"]}]),
            level("MatCount", nodes=[{"mesh": 1, "materials": ["Gray"]}]),
            level("PrimMats", nodes=[{"primitive": "sphere", "materials": []}]),
            level("BothShapes", nodes=[{"mesh": 0, "primitive": "cube", "materials": ["Gray"]}]),
            level("LooseMats", nodes=[{"materials": ["Gray"]}]),
            level("PrimBad", nodes=[{"primitive": "torus", "materials": ["Gray"]}]),
            level("ShapeBad", nodes=[{"colliders": [{"shape": "terrain"}]}]),
            level("BoxSize", nodes=[{"colliders": [{"shape": "box", "size": [1, 0, 1]}]}]),
            level("MeshColl", nodes=[{"colliders": [{"shape": "mesh"}]}]),
            level("TwoSuns", nodes=[{"light": {"type": "directional"}}, FLOOR, {"light": {"type": "directional"}}]),
            level("LightType", nodes=[{"light": {"type": "area"}}]),
            level("SpotAngle", nodes=[{"light": {"type": "spot", "spotAngle": 180}}]),
            level("Inner", nodes=[{"light": {"type": "spot", "spotAngle": 40, "innerAngle": 50}}]),
            level("Range", nodes=[{"light": {"type": "point", "range": 0}}]),
            level("FogDensity", fog={"color": [1, 1, 1], "density": 2}),
            level("FogColor", fog={"density": 0.1}),
            level("AmbientMax", ambient={"color": [1, 1, 1], "intensity": 9}),
            level("SkyColor", sky={"color": [2, 0, 0]}),
            level("PictureExt", picture="levels/a.bmp"),
            level("PicturePath", picture="../a.png"),
            level("ScaleZero", nodes=[{"scale": [1, 0, 1]}]),
            level("DrawNeg", drawDistance=-1),
            level("ReturnText", returnToHub="yes"),
            "not an object",
        ]),
        "expected": {"error": None, "levels": ["Good"], "skipped": [
            ["levels[1]", "id: is required."],
            ["levels[2]", "id: must be letters, digits, and underscores."],
            ["levels[3]", "id: another level already has the id Good."],
            ["NoName", "name: is required."],
            ["EmptyName", "name: must not be empty."],
            ["NoSpawn", "spawn: is required."],
            ["SpawnRot", "spawn.rot: must be a rotation: 4 numbers of length 1."],
            ["GuidBad", "sceneGuid: must be 32 hex digits."],
            ["GuidIndoor", "sceneGuid: is the Indoor Range's own. Leave it out, or give the level its own."],
            ["ContentBad", "contentId: must be a full content ID that starts with extref://."],
            ["NoNodes", "nodes: must have at least one node."],
            ["ParentLater", "nodes[0].parent: must be the index of an earlier node."],
            ["MeshUnknown", "nodes[0].mesh: items.json has no mesh 9."],
            ["MatUnknown", "nodes[0].materials[0]: items.json has no material Glass."],
            ["MatBroken", "nodes[0].materials[0]: material Broken: the file tex/missing.f45t is missing."],
            ["MatCount", "nodes[0].materials: must name 2 materials, one per submesh of mesh 1."],
            ["PrimMats", "nodes[0].materials: must name exactly 1 material for a primitive."],
            ["BothShapes", "nodes[0].primitive: a node has a mesh or a primitive, not both."],
            ["LooseMats", "nodes[0].materials: a node without a mesh or a primitive has no materials."],
            ["PrimBad", "nodes[0].primitive: must be one of sphere, cube, cylinder, quad, or capsule."],
            ["ShapeBad", "nodes[0].colliders[0].shape: must be one of box, sphere, capsule, convexMesh, or mesh."],
            ["BoxSize", "nodes[0].colliders[0].size: must be 3 numbers above 0."],
            ["MeshColl", "nodes[0].colliders[0].mesh: is required."],
            ["TwoSuns", "nodes[2].light: a level has at most one directional light, and nodes[0] has one."],
            ["LightType", "nodes[0].light.type: must be one of point, spot, or directional."],
            ["SpotAngle", "nodes[0].light.spotAngle: must be from 0 to 179."],
            ["Inner", "nodes[0].light.innerAngle: must be from 0 to 40."],
            ["Range", "nodes[0].light.range: must be above 0."],
            ["FogDensity", "fog.density: must be from 0 to 1."],
            ["FogColor", "fog.color: is required."],
            ["AmbientMax", "ambient.intensity: must be from 0 to 8."],
            ["SkyColor", "sky.color: must be numbers from 0 to 1."],
            ["PictureExt", "picture: must be a .png or .jpg file."],
            ["PicturePath", "picture: must be a path inside the package, with forward slashes."],
            ["ScaleZero", "nodes[0].scale: must have no 0."],
            ["DrawNeg", "drawDistance: must be 0 or more."],
            ["ReturnText", "returnToHub: must be true or false."],
            ["levels[38]", "level: must be an object."],
        ], "warnings": []},
    },
}


def feature_cases():
    """{feature name: its CASES}, from tests\\levels\\features\\<name>\\cases.py, sorted by name"""
    out = {}
    for path in sorted(glob.glob(os.path.join(FEATURES, "*", "cases.py"))):
        name = os.path.basename(os.path.dirname(path))
        spec = importlib.util.spec_from_file_location("level_feature_cases_" + name, path)
        mod = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(mod)
        out[name] = mod.CASES
    return out


def write_all():
    if os.path.isdir(VECTORS):
        shutil.rmtree(VECTORS)
    names = write_cases(CASES, VECTORS)
    for feature, cases in feature_cases().items():
        names += [feature + "/" + n for n in write_cases(cases, os.path.join(VECTORS, feature))]
    return sorted(names)


def write_cases(cases, folder):
    for name, case in cases.items():
        d = os.path.join(folder, name)
        os.makedirs(d)
        with open(os.path.join(d, "items.json"), "w", encoding="utf-8", newline="\n") as f:
            json.dump(case.get("items", ITEMS), f, indent=1)
            f.write("\n")
        with open(os.path.join(d, "meshes.bin"), "wb") as f:
            f.write(mesh_bin())
        with open(os.path.join(d, "levels.json"), "wb") as f:
            if "raw" in case:
                f.write(case["raw"])
            else:
                f.write((json.dumps(case["levels"], indent=1) + "\n").encode("utf-8"))
        for rel, data in case.get("files", {}).items():
            p = os.path.join(d, *rel.split("/"))
            os.makedirs(os.path.dirname(p), exist_ok=True)
            with open(p, "wb") as f:
                f.write(data)
        with open(os.path.join(d, "expected.json"), "w", encoding="utf-8", newline="\n") as f:
            json.dump(case["expected"], f, indent=1)
            f.write("\n")
    return sorted(cases)


if __name__ == "__main__":
    names = write_all()
    print("wrote %d level vectors in %s" % (len(names), VECTORS))
