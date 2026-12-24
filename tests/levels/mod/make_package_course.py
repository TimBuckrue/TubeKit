"""Writes the item packages of the level feature "course" for the Levels test mod, written by hand as a course editor
would write them (no Unity):

    tests\\levels\\mod\\package_course        items.json, levels.json, picture.png, pack.png: the course "Test Course"
                                             in the pack "TubeKit Test Courses", with every kind of element
    tests\\levels\\mod\\package_course_fail   the course "Test Course Breaks": its second node's mesh has an index past its
                                             vertices, so its build fails half way, after its first node
    tests\\levels\\mod\\package_course_links  the course "Test Course Links": paper riding a moving part, a steel that
                                             opens a door, and a flag that the run's start raises, and "Test Course
                                             Motions", one animated target of each motion
    tests\\levels\\mod\\package_course_stuff  the course "Test Course Stuff": a particle system, a decal, and a terrain
                                             chunk on a stage

    python tests\\levels\\mod\\make_package_course.py

The suite "levels-course" (SelfTestLevelCourse.cs) loads them and its checks name these values.
tests\\levels\\test_levels.py reads every package folder of the test mod with both readers.
"""
import json
import os
import struct
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "package_course")
OUT_FAIL = os.path.join(HERE, "package_course_fail")
OUT_LINKS = os.path.join(HERE, "package_course_links")
OUT_STUFF = os.path.join(HERE, "package_course_stuff")

# the values the suite checks (SelfTestLevelCourse.cs names the same)
PACK = "TubeKit Test Courses"
NAME = "Test Course"
DESCRIPTION = "Every element of a dynamic shooting course, for TubeKit's course test."
MEDALS = [2000, 4000, 6000]
START = {"pos": [0, 0, 0], "yaw": 0}
STOPS = [{"pos": [1.3, 1.0, 1.2], "yaw": 0}, {"pos": [-1.3, 1.0, 1.2], "yaw": 0}]
AREAS = [{"pos": [0, 1.5, 0.5], "yaw": 0, "size": [4, 3, 4]}]
STEEL_SIGNAL = "steel down"
# a half turn about the vertical: the element's front faces the start, which looks along +z
FACE = [0.0, 1.0, 0.0, 0.0]
STAGED = "extref://footlong.base/Item/Target_PopSteelPlate20cm"


def target(ttype, pos, variant=None, **extra):
    t = {"kind": "courseTarget", "type": ttype, "pos": list(pos), "rot": FACE}
    if variant is not None:
        t["variant"] = variant
    t.update(extra)
    return t


SPAWNS = [
    target("paper", (-1.5, 1.2, 8.0)),                                     # 0: two shots at A
    target("paper", (1.5, 1.2, 8.0)),                                      # 1: one shot at C, one at D
    target("noShoot", (0.0, 1.2, 10.0)),                                   # 2: left alone
    target("steel", (-3.5, 0.0, 7.0), "plate20", send=STEEL_SIGNAL),       # 3: shot down, sends the signal
    target("animated", (3.5, 1.2, 9.0), motion="slideUp", on=STEEL_SIGNAL),  # 4: started by the steel
    target("animated", (5.5, 1.2, 11.0), motion="swingLeft"),              # 5: started by the run
    target("paper", (-5.5, 1.2, 12.0), "tuxedo"),
    target("paper", (-2.5, 1.2, 14.0), "halfLeft"),
    target("steel", (0.0, 0.0, 13.0), "popper"),
    target("steel", (2.5, 0.0, 13.0), "pepper"),
    target("spinner", (7.0, 0.0, 16.0), "texasStar4"),
    target("plateRack", (-7.0, 0.0, 16.0)),
    target("plinth", (-1.0, 1.1, 2.2), "left", send="plinth held", sendOff="plinth let go"),
    target("climb", (5.0, 1.5, 3.0), "long"),
    {"kind": "item", "id": STAGED, "pos": [-2.0, 0.95, 1.5]},             # 14: a staged item on the table
]

MATERIALS = [
    {"id": "Ground", "color": [0.5, 0.5, 0.48], "roughness": 0.95},
    {"id": "Wall", "color": [0.78, 0.72, 0.6], "roughness": 0.9},
    {"id": "Wood", "color": [0.62, 0.45, 0.25], "roughness": 0.8},
]


def box(name, mat, pos, scale):
    return {"name": name, "primitive": "cube", "materials": [mat], "pos": list(pos), "scale": list(scale),
            "colliders": [{"shape": "box", "size": [1, 1, 1]}]}


NODES = [
    box("Floor", "Ground", (0, -0.5, 8), (32, 1, 40)),
    box("Back Wall", "Wall", (0, 2, 28.5), (32, 4, 1)),
    box("Front Wall", "Wall", (0, 2, -12.5), (32, 4, 1)),
    box("Left Wall", "Wall", (-16.5, 2, 8), (1, 4, 42)),
    box("Right Wall", "Wall", (16.5, 2, 8), (1, 4, 42)),
    box("Table", "Wood", (-2, 0.45, 1.5), (1.2, 0.9, 0.6)),
    {"name": "Sun", "rot": [0.3535534, 0.3535534, -0.1464466, 0.8535534], "light": {"type": "directional", "color": [1, 0.97, 0.9], "intensity": 1.1}},
]


def png(w, h, color_at):
    """a PNG file of w x h pixels, color_at(x, y) gives (r, g, b), no library needed"""
    rows = b""
    for y in range(h):
        rows += b"\x00" + b"".join(bytes(color_at(x, y)) for x in range(w))

    def chunk(kind, data):
        c = struct.pack(">I", len(data)) + kind + data
        return c + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(rows, 9)) + chunk(b"IEND", b""))


def picture(x, y):
    # a target's rings on a blue ground, so a test picture shows it is the course's own
    cx, cy = x - 128, y - 64
    r = (cx * cx + cy * cy) ** 0.5
    if r < 20:
        return (230, 60, 40)
    if r < 44:
        return (240, 230, 210)
    if r < 56:
        return (230, 60, 40)
    return (40, 90, 170)


def cover(x, y):
    return (30, 140, 90) if (x // 40 + y // 40) % 2 == 0 else (20, 100, 60)


def course_level():
    return {
        "id": "TestCourse",
        "name": NAME,
        "description": DESCRIPTION,
        "picture": "picture.png",
        "spawn": {"pos": [0, 0, 0]},
        "sky": {"color": [0.5, 0.65, 0.85]},
        "ambient": {"color": [0.55, 0.58, 0.62]},
        "course": {"pack": PACK, "packPicture": "pack.png", "medals": MEDALS, "kit": "glock", "start": START,
                   "stops": STOPS, "areas": AREAS},
        "spawns": SPAWNS,
        "nodes": NODES,
    }


# the course the runs are scored on: few targets, every one shot, so the score is not swamped by misses. The area is
# wide, so the desktop's head stands in it wherever the game puts it near the start
SCORING_NAME = "Test Course Scoring"
SCORING_AREAS = [{"pos": [0, 2, 0], "yaw": 0, "size": [8, 4, 8]}]
SCORING_SPAWNS = [
    target("paper", (-1.0, 1.3, 6.0)),                                     # 0
    target("paper", (1.0, 1.3, 6.0)),                                      # 1
    target("steel", (-2.5, 0.0, 5.0), "plate20", send=STEEL_SIGNAL),       # 2
    target("animated", (2.5, 1.3, 7.0), motion="slideUp", on=STEEL_SIGNAL),  # 3
]


def scoring_level():
    return {
        "id": "TestCourseScoring",
        "name": SCORING_NAME,
        "description": "Two paper targets, a steel, and a slider the steel starts.",
        "spawn": {"pos": [0, 0, 0]},
        "sky": {"color": [0.55, 0.6, 0.7]},
        "ambient": {"color": [0.6, 0.6, 0.6]},
        "course": {"pack": PACK, "medals": [1000, 3000, 5000], "kit": "glock", "start": START,
                   "stops": STOPS[:1], "areas": SCORING_AREAS},
        "spawns": SCORING_SPAWNS,
        "nodes": [box("Floor", "Ground", (0, -0.5, 5), (20, 1, 24)),
                  box("Back Wall", "Wall", (0, 2, 17.5), (20, 4, 1)),
                  box("Front Wall", "Wall", (0, 2, -7.5), (20, 4, 1)),
                  box("Left Wall", "Wall", (-10.5, 2, 5), (1, 4, 26)),
                  box("Right Wall", "Wall", (10.5, 2, 5), (1, 4, 26))],
    }


# the links (suite levels-course-links): paper riding a moving part, a steel that opens a door, a flag the run's start
# raises, all put back at each start of a run
LINKS_PACK = "TubeKit Test Links"
LIFT_NODE, DOOR_NODE, FLAG_NODE = 1, 2, 3
LIFT_FROM, LIFT_TO = [-2.0, 0.5, 8.0], [2.0, 0.5, 8.0]
DOOR_FROM, DOOR_TO = [0.0, 1.0, 11.0], [0.0, 3.5, 11.0]
FLAG_FROM, FLAG_TO = [3.0, 0.5, 5.0], [3.0, 2.5, 5.0]


def links_level():
    return {
        "id": "LinksCourse",
        "name": "Test Course Links",
        "description": "Paper on a moving part, a steel that opens a door, and a flag the run raises.",
        "spawn": {"pos": [0, 0, 0]},
        "ambient": {"color": [0.6, 0.6, 0.6]},
        "course": {"pack": LINKS_PACK, "medals": [100, 200, 300], "start": START, "stops": STOPS[:1], "areas": SCORING_AREAS},
        "spawns": [
            target("paper", (LIFT_FROM[0], 1.6, LIFT_FROM[2]), rides=LIFT_NODE),          # 0: rides the lift
            target("steel", (-3.0, 0.0, 6.0), "plate20", send=STEEL_SIGNAL),               # 1: opens the door
        ],
        "nodes": [
            box("Floor", "Ground", (0, -0.5, 6), (20, 1, 24)),
            box("Lift", "Wood", LIFT_FROM, (1.2, 0.2, 1.2)),
            box("Door", "Wall", DOOR_FROM, (3, 2, 0.3)),
            box("Flag", "Wood", FLAG_FROM, (0.3, 1, 0.3)),
        ],
        "motions": [
            {"node": LIFT_NODE, "length": 4, "plays": "pingPong", "tracks": [{"node": LIFT_NODE, "pos": [[0] + LIFT_FROM, [4] + LIFT_TO]}]},
            {"node": DOOR_NODE, "length": 1, "starts": "signal", "tracks": [{"node": DOOR_NODE, "pos": [[0] + DOOR_FROM, [1] + DOOR_TO]}]},
            {"node": FLAG_NODE, "length": 1, "starts": "signal", "tracks": [{"node": FLAG_NODE, "pos": [[0] + FLAG_FROM, [1] + FLAG_TO]}]},
        ],
        "listeners": [
            {"node": DOOR_NODE, "signal": STEEL_SIGNAL, "do": "play"},
            {"node": FLAG_NODE, "signal": "run started", "do": "play"},
        ],
    }


MOTIONS = ["slideUp", "slideLeft", "slideRight", "swingLeft", "swingRight"]


def motions_level():
    """five animated targets, each of one motion, all started by the run"""
    return {
        "id": "MotionsCourse",
        "name": "Test Course Motions",
        "description": "The five motions of animated paper, started by the run.",
        "spawn": {"pos": [0, 0, 0]},
        "ambient": {"color": [0.6, 0.6, 0.6]},
        "course": {"pack": LINKS_PACK, "medals": [100, 200, 300], "start": START, "stops": STOPS[:1], "areas": SCORING_AREAS},
        "spawns": [target("animated", (-6.0 + 3.0 * k, 1.3, 9.0), motion=m) for k, m in enumerate(MOTIONS)],
        "nodes": [box("Floor", "Ground", (0, -0.5, 6), (24, 1, 24))],
    }


# the stage's other features (suite levels-course-stuff): a particle system, a decal on the floor, and a terrain chunk
# (a mesh with its mesh collider, as TubeKit for Unity writes a terrain) standing between the start and a paper target
STUFF_PACK = "TubeKit Test Stuff"


def chunk_mesh():
    """a wall of terrain, 4 m wide and 3 m high, 5 x 5 points with a gentle bulge, facing the start: positions and 16-bit
    indices"""
    pts, idx = [], []
    for j in range(5):
        for i in range(5):
            x, y = -2.0 + i, j * 0.75
            z = 0.15 * (1 - abs(i - 2) / 2.0) * (1 - abs(j - 2) / 2.0)
            pts.append((x, y, z))
    for j in range(4):
        for i in range(4):
            a, b2, c, d = j * 5 + i, j * 5 + i + 1, (j + 1) * 5 + i, (j + 1) * 5 + i + 1
            # one face, toward the shooter, as a terrain's chunk faces up: a mesh with faces both ways at one place is a
            # pass of no thickness to the game's bullets (an entry and an exit at the same point), and they can go through
            idx += [a, c, b2, b2, c, d]
    blob = b"".join(struct.pack("<3f", *p) for p in pts) + struct.pack("<%dH" % len(idx), *idx)
    blob += bytes((-len(blob)) % 16)
    lo = [min(p[k] for p in pts) for k in range(3)]
    hi = [max(p[k] for p in pts) for k in range(3)]
    return blob, {"id": 0, "name": "Terrain Chunk 0 0", "off": 0, "len": len(blob), "v": len(pts), "i": len(idx), "flags": 0,
                  "sub": [[0, len(idx)]], "bounds": lo + hi}


def stuff_level():
    return {
        "id": "StuffCourse",
        "name": "Test Course Stuff",
        "description": "Smoke, a decal, and a terrain wall on a course's stage.",
        "spawn": {"pos": [0, 0, 0]},
        "ambient": {"color": [0.6, 0.6, 0.6]},
        "course": {"pack": STUFF_PACK, "medals": [100, 200, 300], "start": START, "stops": STOPS[:1], "areas": SCORING_AREAS},
        "spawns": [target("paper", (0, 1.3, 10))],
        "nodes": [
            box("Floor", "Ground", (0, -0.5, 6), (20, 1, 24)),
            {"name": "Smoke", "pos": [-3, 0.5, 6], "particles": {"main": {"maxParticles": 200, "startLifetime": {"c": 2}, "startSpeed": {"c": 1}},
                                                                  "emission": {"rateOverTime": {"c": 30}}, "renderer": {"material": "Smoke"}}},
            {"name": "Decal", "primitive": "quad", "materials": ["Decal"], "pos": [2, 0.005, 3], "rot": [0.7071068, 0, 0, 0.7071068], "scale": [1.5, 1.5, 1]},
            {"name": "Terrain Chunk 0 0", "mesh": 0, "materials": ["Ground"], "pos": [0, 0, 6], "colliders": [{"shape": "mesh", "mesh": 0}]},
        ],
    }


def write(folder, items, levels, files=None):
    os.makedirs(folder, exist_ok=True)
    with open(os.path.join(folder, "items.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(items, f, indent=1)
        f.write("\n")
    with open(os.path.join(folder, "levels.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(levels, f, indent=1)
        f.write("\n")
    for name, data in (files or {}).items():
        with open(os.path.join(folder, name), "wb") as f:
            f.write(data)


def main():
    items = {"format": "tubekit.items", "version": 1, "producer": "make_package_course", "source": "TubeKit's level test",
             "materials": MATERIALS, "items": []}
    levels = {"format": "tubekit.levels", "version": 2, "minReader": 2, "producer": "make_package_course", "levels": [course_level(), scoring_level()]}
    write(OUT, items, levels, {"picture.png": png(256, 128, picture), "pack.png": png(120, 180, cover)})

    # the course that breaks half way: 3 vertices, and an index of 99
    blob = bytes(36) + struct.pack("<HHH", 99, 0, 1) + bytes(2)
    fail_items = dict(items)
    fail_items["meshes"] = [{"id": 0, "name": "Broken", "off": 0, "len": len(blob), "v": 3, "i": 3, "flags": 0,
                             "sub": [[0, 3]], "bounds": [0, 0, 0, 1, 1, 1]}]
    fail = {
        "id": "BreaksCourse",
        "name": "Test Course Breaks",
        "description": "Its build fails half way, on purpose.",
        "spawn": {"pos": [0, 0, 0]},
        "course": {"pack": PACK, "medals": [100, 200, 300], "start": START, "stops": STOPS[:1], "areas": AREAS},
        "spawns": [target("paper", (0, 1.2, 6))],
        "nodes": [box("Floor", "Ground", (0, -0.5, 4), (12, 1, 16)),
                  {"name": "Broken", "mesh": 0, "materials": ["Wall"], "pos": [0, 0, 5]}],
    }
    write(OUT_FAIL, fail_items, {"format": "tubekit.levels", "version": 2, "minReader": 2, "producer": "make_package_course", "levels": [fail]},
          {"meshes.bin": blob})
    write(OUT_LINKS, items, {"format": "tubekit.levels", "version": 2, "minReader": 2, "producer": "make_package_course", "levels": [links_level(), motions_level()]})
    blob, mesh = chunk_mesh()
    stuff_items = {"format": "tubekit.items", "version": 9, "producer": "make_package_course", "source": "TubeKit's level test",
                   "materials": MATERIALS + [{"id": "Smoke", "blend": "transparent", "color": [0.8, 0.8, 0.8, 0.6], "particle": {}},
                                             {"id": "Decal", "blend": "transparent", "lit": True, "decal": 1, "color": [0.9, 0.75, 0.1, 0.9]}],
                   "meshes": [mesh], "items": []}
    write(OUT_STUFF, stuff_items, {"format": "tubekit.levels", "version": 2, "minReader": 2, "producer": "make_package_course", "levels": [stuff_level()]},
          {"meshes.bin": blob})
    print("wrote", OUT, OUT_FAIL, OUT_LINKS, "and", OUT_STUFF)


if __name__ == "__main__":
    main()
