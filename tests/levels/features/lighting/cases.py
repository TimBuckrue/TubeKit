"""The vectors of the level feature "lighting" (make_vectors.py writes them into tests\\levels\\vectors\\lighting)."""
import copy
import struct

from make_vectors import FLOOR, ITEMS, level, mesh_bin, top

PROBE = {"pos": [0, 1.5, 0], "size": [10, 4, 10]}
FULL_PROBE = {"pos": [2, 1, -3], "rot": [0, 0.7071068, 0, 0.7071068], "size": [6, 3, 8], "center": [0, 0.5, 0],
              "boxProjection": True, "blendDistance": 0.5, "importance": 3, "intensity": 1.2, "resolution": 256,
              "near": 0.1, "far": 80, "background": [0.1, 0.2, 0.3]}

LEFT = " The level loads without this reflection probe."
SKY_LEFT = " The level shows its sky color instead."
AMB_LEFT = " The level takes its ambient color instead."
PROBES_LEFT = " Moving things take the ambient light instead."
SH = [0.4, 0.01, -0.02, 0.03, 0, 0.001, -0.004, 0.002, 0.01] * 3
# a cubemap file only needs to exist for the readers: its content is checked by the game when it loads it
CUBE = {"light/sky.f45c": b"F45C"}

# items.json with a third mesh that has second UVs (uv1, flag 8): a lightmapped node needs one
LM_ITEMS = copy.deepcopy(ITEMS)
LM_ITEMS["meshes"].append({"id": 2, "name": "LitTri", "off": 96, "len": 80, "v": 3, "i": 3, "flags": 8, "sub": [[0, 3]], "bounds": [0, 0, 0, 1, 1, 0]})
LM_BIN = mesh_bin() + (struct.pack("<9f", 0, 0, 0, 1, 0, 0, 0, 1, 0) + struct.pack("<6f", 0, 0, 1, 0, 0, 1) + struct.pack("<3H", 0, 1, 2)).ljust(80, b"\0")
LM_FILES = {"meshes.bin": LM_BIN, "light/lm0.f45t": b"F45T", "light/lm1.f45t": b"F45T", "light/dir0.f45t": b"F45T"}
LIT = {"name": "Wall", "mesh": 2, "materials": ["Gray"], "lightmap": {"index": 0, "scaleOffset": [0.5, 0.5, 0, 0.5]}}

CASES = {
    # a level of format 1 has no field: no reflection probe of its own (the game still gives it the environment probe)
    "ok_format1_none": {
        "levels": top([level("Yard")]),
        "expected": {"error": None, "levels": ["Yard"], "skipped": [], "warnings": []},
    },
    "ok_reflections": {
        "levels": top([level("Room", lighting={"reflections": [PROBE, FULL_PROBE]}),
                       level("Empty", lighting={}), level("NullList", lighting={"reflections": None})], version=2),
        "expected": {"error": None, "levels": ["Room", "Empty", "NullList"], "skipped": [], "warnings": []},
    },
    # a probe with a mistake is left out with a warning, and the level reads
    "warn_reflections": {
        "levels": top([level("Room", lighting={"reflections": [
            PROBE,
            "a probe",
            {"size": [1, 1, 1]},
            {"pos": [0, 0, 0], "size": [1, 0, 1]},
            {"pos": [0, 0, 0], "size": [1, 1, 1], "resolution": 100},
            {"pos": [0, 0, 0], "size": [1, 1, 1], "resolution": 2048},
            {"pos": [0, 0, 0], "size": [1, 1, 1], "near": 0},
            {"pos": [0, 0, 0], "size": [1, 1, 1], "near": 5, "far": 5},
            {"pos": [0, 0, 0], "size": [1, 1, 1], "importance": 1001},
            {"pos": [0, 0, 0], "size": [1, 1, 1], "importance": 1.5},
            {"pos": [0, 0, 0], "size": [1, 1, 1], "blendDistance": -1},
            {"pos": [0, 0, 0], "size": [1, 1, 1], "boxProjection": "yes"},
            {"pos": [0, 0, 0], "size": [1, 1, 1], "background": [2, 0, 0]},
            {"pos": [0, 0, 0], "size": [1, 1, 1], "rot": [0, 0, 0, 2]},
            {"pos": [0, 0, 0], "size": [1, 1, 1], "resolution": 0},
        ]}), level("NotList", lighting={"reflections": {"pos": [0, 0, 0]}})], version=2),
        "expected": {"error": None, "levels": ["Room", "NotList"], "skipped": [], "warnings": [
            "Room: lighting.reflections[1]: must be an object." + LEFT,
            "Room: lighting.reflections[2].pos: is required." + LEFT,
            "Room: lighting.reflections[3].size: must be 3 numbers above 0." + LEFT,
            "Room: lighting.reflections[4].resolution: must be 16, 32, 64, 128, 256, 512, or 1024." + LEFT,
            "Room: lighting.reflections[5].resolution: must be 16, 32, 64, 128, 256, 512, or 1024." + LEFT,
            "Room: lighting.reflections[6].near: must be above 0." + LEFT,
            "Room: lighting.reflections[7].far: must be above near." + LEFT,
            "Room: lighting.reflections[8].importance: must be from 0 to 1000." + LEFT,
            "Room: lighting.reflections[9].importance: must be a whole number." + LEFT,
            "Room: lighting.reflections[10].blendDistance: must be 0 or more." + LEFT,
            "Room: lighting.reflections[11].boxProjection: must be true or false." + LEFT,
            "Room: lighting.reflections[12].background: must be numbers from 0 to 1." + LEFT,
            "Room: lighting.reflections[13].rot: must be a rotation: 4 numbers of length 1." + LEFT,
            "Room: lighting.reflections[14].resolution: must be 1 or more." + LEFT,
            "NotList: lighting.reflections: must be a list. The level loads without its reflection probes.",
        ]},
    },
    "warn_too_many": {
        "levels": top([level("Hall", lighting={"reflections": [dict(PROBE, pos=[i, 1, 0]) for i in range(66)]})], version=2),
        "expected": {"error": None, "levels": ["Hall"], "skipped": [], "warnings": [
            "Hall: lighting.reflections: a level has at most 64 reflection probes, so the ones after the first 64 are left out.",
        ]},
    },
    "skips": {
        "levels": top([level("Good", lighting={"reflections": [PROBE]}), level("Text", lighting="bright"),
                       level("List", lighting=[PROBE])], version=2),
        "expected": {"error": None, "levels": ["Good"], "skipped": [
            ["Text", "lighting: must be an object."],
            ["List", "lighting: must be an object."],
        ], "warnings": []},
    },
    "ok_sky": {
        "levels": top([level("Sky", sky={"color": [0.5, 0.6, 0.8]}, lighting={"sky": {"cubemap": "light/sky.f45c"}, "ambient": {"probe": SH}}),
                       level("SkyFull", sky={"color": [0.5, 0.6, 0.8]}, lighting={"sky": {"cubemap": "light/sky.f45c", "exposure": 1.5, "rotation": 90, "tint": [0.4, 0.5, 0.6]}})],
                      version=2),
        "files": CUBE,
        "expected": {"error": None, "levels": ["Sky", "SkyFull"], "skipped": [], "warnings": []},
    },
    "warn_sky": {
        "levels": top([
            level("Missing", lighting={"sky": {"cubemap": "light/gone.f45c"}}),
            level("NoCube", lighting={"sky": {}}),
            level("Ext", lighting={"sky": {"cubemap": "light/sky.png"}}),
            level("Path", lighting={"sky": {"cubemap": "../sky.f45c"}}),
            level("Number", lighting={"sky": {"cubemap": 3}}),
            level("Exposure", lighting={"sky": {"cubemap": "light/sky.f45c", "exposure": 9}}),
            level("Rotation", lighting={"sky": {"cubemap": "light/sky.f45c", "rotation": -1}}),
            level("Tint", lighting={"sky": {"cubemap": "light/sky.f45c", "tint": [1, 2, 1]}}),
            level("SkyText", lighting={"sky": "blue"}),
            level("Short", lighting={"ambient": {"probe": [0.1] * 26}}),
            level("NoProbe", lighting={"ambient": {}}),
            level("AmbText", lighting={"ambient": [1, 2]}),
        ], version=2),
        "files": CUBE,
        "expected": {"error": None, "levels": ["Missing", "NoCube", "Ext", "Path", "Number", "Exposure", "Rotation", "Tint", "SkyText", "Short", "NoProbe", "AmbText"],
                     "skipped": [], "warnings": [
            "Missing: lighting.sky.cubemap: the file light/gone.f45c is missing." + SKY_LEFT,
            "NoCube: lighting.sky.cubemap: is required." + SKY_LEFT,
            "Ext: lighting.sky.cubemap: must be a .f45c file." + SKY_LEFT,
            "Path: lighting.sky.cubemap: must be a path inside the package, with forward slashes." + SKY_LEFT,
            "Number: lighting.sky.cubemap: must be a path in the package." + SKY_LEFT,
            "Exposure: lighting.sky.exposure: must be from 0 to 8." + SKY_LEFT,
            "Rotation: lighting.sky.rotation: must be from 0 to 360." + SKY_LEFT,
            "Tint: lighting.sky.tint: must be numbers from 0 to 1." + SKY_LEFT,
            "SkyText: lighting.sky: must be an object." + SKY_LEFT,
            "Short: lighting.ambient.probe: must be 27 numbers." + AMB_LEFT,
            "NoProbe: lighting.ambient.probe: is required." + AMB_LEFT,
            "AmbText: lighting.ambient: must be an object." + AMB_LEFT,
        ]},
    },
    "ok_lightmaps": {
        "items": LM_ITEMS,
        "levels": top([level("Baked", nodes=[FLOOR, LIT, dict(LIT, lightmap={"index": 1, "scaleOffset": [1, 1, 0, 0]})],
                             lighting={"lightmaps": {"maps": [{"color": "light/lm0.f45t"}, {"color": "light/lm1.f45t"}]}}),
                       level("Directional", nodes=[FLOOR, LIT],
                             lighting={"lightmaps": {"mode": "directional", "maps": [{"color": "light/lm0.f45t", "dir": "light/dir0.f45t"}]}})],
                      version=2, minReader=2),
        "files": LM_FILES,
        "expected": {"error": None, "levels": ["Baked", "Directional"], "skipped": [], "warnings": []},
    },
    "skips_lightmaps": {
        "items": LM_ITEMS,
        "levels": top([
            level("Good", nodes=[FLOOR, LIT], lighting={"lightmaps": {"maps": [{"color": "light/lm0.f45t"}]}}),
            level("Missing", nodes=[FLOOR], lighting={"lightmaps": {"maps": [{"color": "light/gone.f45t"}]}}),
            level("NoColor", nodes=[FLOOR], lighting={"lightmaps": {"maps": [{}]}}),
            level("Ext", nodes=[FLOOR], lighting={"lightmaps": {"maps": [{"color": "light/lm0.exr"}]}}),
            level("Path", nodes=[FLOOR], lighting={"lightmaps": {"maps": [{"color": "../lm0.f45t"}]}}),
            level("Mode", nodes=[FLOOR], lighting={"lightmaps": {"mode": "shadowmask", "maps": []}}),
            level("NoMaps", nodes=[FLOOR], lighting={"lightmaps": {}}),
            level("DirFlat", nodes=[FLOOR], lighting={"lightmaps": {"maps": [{"color": "light/lm0.f45t", "dir": "light/dir0.f45t"}]}}),
            level("DirMissing", nodes=[FLOOR], lighting={"lightmaps": {"mode": "directional", "maps": [{"color": "light/lm0.f45t"}]}}),
            level("TooMany", nodes=[FLOOR], lighting={"lightmaps": {"maps": [{"color": "light/lm0.f45t"}] * 33}}),
            level("Index", nodes=[FLOOR, dict(LIT, lightmap={"index": 1, "scaleOffset": [1, 1, 0, 0]})], lighting={"lightmaps": {"maps": [{"color": "light/lm0.f45t"}]}}),
            level("NoBake", nodes=[FLOOR, LIT]),
            level("Primitive", nodes=[dict(FLOOR, lightmap={"index": 0, "scaleOffset": [1, 1, 0, 0]})], lighting={"lightmaps": {"maps": [{"color": "light/lm0.f45t"}]}}),
            level("NoUv1", nodes=[FLOOR, dict(LIT, mesh=0)], lighting={"lightmaps": {"maps": [{"color": "light/lm0.f45t"}]}}),
            level("ScaleOffset", nodes=[FLOOR, dict(LIT, lightmap={"index": 0, "scaleOffset": [1, 1]})], lighting={"lightmaps": {"maps": [{"color": "light/lm0.f45t"}]}}),
            level("IndexBig", nodes=[FLOOR, dict(LIT, lightmap={"index": 32, "scaleOffset": [1, 1, 0, 0]})], lighting={"lightmaps": {"maps": [{"color": "light/lm0.f45t"}]}}),
        ], version=2, minReader=2),
        "files": LM_FILES,
        "expected": {"error": None, "levels": ["Good"], "skipped": [
            ["Missing", "lighting.lightmaps.maps[0].color: the file light/gone.f45t is missing."],
            ["NoColor", "lighting.lightmaps.maps[0].color: is required."],
            ["Ext", "lighting.lightmaps.maps[0].color: must be a .f45t file."],
            ["Path", "lighting.lightmaps.maps[0].color: must be a path inside the package, with forward slashes."],
            ["Mode", "lighting.lightmaps.mode: must be one of nonDirectional or directional."],
            ["NoMaps", "lighting.lightmaps.maps: is required."],
            ["DirFlat", "lighting.lightmaps.maps[0].dir: a non-directional lightmap has no direction map."],
            ["DirMissing", "lighting.lightmaps.maps[0].dir: is required."],
            ["TooMany", "lighting.lightmaps.maps: a level has at most 32 lightmaps."],
            ["Index", "nodes[1].lightmap.index: the level has 1 lightmap."],
            ["NoBake", "nodes[1].lightmap.index: the level has 0 lightmaps."],
            ["Primitive", "nodes[0].lightmap: a lightmapped node needs a mesh with its second UVs (uv1)."],
            ["NoUv1", "nodes[1].lightmap: mesh 0 has no second UVs (uv1), which a lightmap needs."],
            ["ScaleOffset", "nodes[1].lightmap.scaleOffset: must be 4 numbers."],
            ["IndexBig", "nodes[1].lightmap.index: must be from 0 to 31."],
        ], "warnings": []},
    },
    "probes": {
        "levels": top([
            level("Good", lighting={"probes": {"file": "light/p.bin", "count": 2}}),
            level("Size", lighting={"probes": {"file": "light/p.bin", "count": 3}}),
            level("Missing", lighting={"probes": {"file": "light/gone.bin", "count": 2}}),
            level("Ext", lighting={"probes": {"file": "light/p.dat", "count": 2}}),
            level("Path", lighting={"probes": {"file": "/p.bin", "count": 2}}),
            level("Count", lighting={"probes": {"file": "light/p.bin", "count": 4605}}),
            level("Zero", lighting={"probes": {"file": "light/p.bin", "count": 0}}),
            level("NoFile", lighting={"probes": {"count": 2}}),
            level("Text", lighting={"probes": "many"}),
        ], version=2),
        "files": {"light/p.bin": b"TKLP" + struct.pack("<2I", 1, 2) + b"\0" * 240},
        "expected": {"error": None, "levels": ["Good", "Size", "Missing", "Ext", "Path", "Count", "Zero", "NoFile", "Text"], "skipped": [], "warnings": [
            "Size: lighting.probes.file: is 252 bytes, and 3 probes take 372." + PROBES_LEFT,
            "Missing: lighting.probes.file: the file light/gone.bin is missing." + PROBES_LEFT,
            "Ext: lighting.probes.file: must be a .bin file." + PROBES_LEFT,
            "Path: lighting.probes.file: must be a path inside the package, with forward slashes." + PROBES_LEFT,
            "Count: lighting.probes.count: must be from 1 to 4604." + PROBES_LEFT,
            "Zero: lighting.probes.count: must be from 1 to 4604." + PROBES_LEFT,
            "NoFile: lighting.probes.file: is required." + PROBES_LEFT,
            "Text: lighting.probes: must be an object." + PROBES_LEFT,
        ]},
    },
}
