"""The vectors of the level feature "course" and its spawn kind "courseTarget" (make_vectors.py writes them into
tests\\levels\\vectors\\course).
"""
from make_vectors import FLOOR, level, top

FACE = [0, 1, 0, 0]
START = {"pos": [0, 0, 0], "yaw": 0}
STOP = {"pos": [1, 1, 1], "yaw": 0}
AREA = {"pos": [0, 1.5, 0], "yaw": 0, "size": [4, 3, 4]}


def course(**over):
    c = {"medals": [1000, 2000, 3000], "start": START, "stops": [STOP], "areas": [AREA]}
    c.update(over)
    return {k: v for k, v in c.items() if v is not None}


def target(ttype, pos=(0, 1.2, 8), **over):
    t = {"kind": "courseTarget", "type": ttype, "pos": list(pos), "rot": FACE}
    t.update(over)
    return t


def course_level(lid, c=None, spawns=None, **over):
    return level(lid, course=c if c is not None else course(), spawns=spawns if spawns is not None else [], nodes=[FLOOR], **over)


def ok(levels, warnings=None, version=2, **kw):
    return {"levels": top(levels, version=version, minReader=2), "expected": {"error": None, "levels": [l["id"] for l in levels], "skipped": [], "warnings": warnings or []}, **kw}


CASES = {
    # ------------------------------------------------------------------ the course block
    "ok_course": ok([course_level("Course", course(pack="My Courses", kit="modern1911", start={"pos": [0, 0, -5], "yaw": 90},
                                                   stops=[STOP, {"pos": [-1, 1, 1], "yaw": -45.5}],
                                                   areas=[AREA, {"pos": [0, 1.5, 6], "yaw": 15, "size": [2, 3, 2]}]))]),
    "ok_course_defaults": ok([course_level("Plain")]),
    "ok_stage_edges": ok([course_level("Edges", course(start={"pos": [-80, -4, 80]}, stops=[{"pos": [80, 36, -80]}]))]),
    "warn_pack_picture_missing": ok([course_level("Cover", course(packPicture="covers/pack.png"))], warnings=[
        "Cover: course.packPicture: the file covers/pack.png is missing, so the pack shows the game's cover.",
    ]),
    "skips_course": {
        "levels": top([
            course_level("Good"),
            course_level("NotObject", ["course"]),
            course_level("PackEmpty", course(pack=" ")),
            course_level("PackLong", course(pack="x" * 65)),
            course_level("PackPictureBad", course(packPicture="pack.tga")),
            course_level("NoMedals", course(medals=None)),
            course_level("TwoMedals", course(medals=[1, 2])),
            course_level("MedalsFlat", course(medals=[1000, 1000, 3000])),
            course_level("MedalsDown", course(medals=[3000, 2000, 1000])),
            course_level("MedalZero", course(medals=[0, 2000, 3000])),
            course_level("MedalHalf", course(medals=[1000.5, 2000, 3000])),
            course_level("MedalHuge", course(medals=[1000, 2000, 10000001])),
            course_level("KitBad", course(kit="ak47")),
            course_level("NoStart", course(start=None)),
            course_level("StartOff", course(start={"pos": [0, 0, 81]})),
            course_level("StartLow", course(start={"pos": [0, -4.5, 0]})),
            course_level("YawBig", course(start={"pos": [0, 0, 0], "yaw": 400})),
            course_level("NoStops", course(stops=[])),
            course_level("ThreeStops", course(stops=[STOP, STOP, STOP])),
            course_level("StopOff", course(stops=[{"pos": [100, 0, 0]}])),
            course_level("NoAreas", course(areas=[])),
            course_level("ManyAreas", course(areas=[AREA] * 17)),
            course_level("AreaNoSize", course(areas=[{"pos": [0, 1, 0]}])),
            course_level("AreaFlat", course(areas=[{"pos": [0, 1, 0], "size": [4, 0, 4]}])),
            course_level("AreaOff", course(areas=[{"pos": [0, 40, 0], "size": [4, 3, 4]}])),
        ], version=2, minReader=2),
        "expected": {"error": None, "levels": ["Good"], "skipped": [
            ["NotObject", "course: must be an object."],
            ["PackEmpty", "course.pack: must be 1 to 64 characters."],
            ["PackLong", "course.pack: must be 1 to 64 characters."],
            ["PackPictureBad", "course.packPicture: must be a .png or .jpg file."],
            ["NoMedals", "course.medals: is required."],
            ["TwoMedals", "course.medals: must be 3 whole numbers: bronze, silver, and gold."],
            ["MedalsFlat", "course.medals: must rise: bronze below silver below gold."],
            ["MedalsDown", "course.medals: must rise: bronze below silver below gold."],
            ["MedalZero", "course.medals[0]: must be from 1 to 10000000."],
            ["MedalHalf", "course.medals[0]: must be a whole number."],
            ["MedalHuge", "course.medals[2]: must be from 1 to 10000000."],
            ["KitBad", "course.kit: must be one of none, glock, modern1911, modern1911Climbing, modern1911Light, mosinNagant, or python."],
            ["NoStart", "course.start: is required."],
            ["StartOff", "course.start.pos: must lie on the stage: x and z from -80 to 80, y from -4 to 36."],
            ["StartLow", "course.start.pos: must lie on the stage: x and z from -80 to 80, y from -4 to 36."],
            ["YawBig", "course.start.yaw: must be from -360 to 360."],
            ["NoStops", "course.stops: must have 1 or 2 stop buttons."],
            ["ThreeStops", "course.stops: must have 1 or 2 stop buttons."],
            ["StopOff", "course.stops[0].pos: must lie on the stage: x and z from -80 to 80, y from -4 to 36."],
            ["NoAreas", "course.areas: must have 1 to 16 areas."],
            ["ManyAreas", "course.areas: must have 1 to 16 areas."],
            ["AreaNoSize", "course.areas[0].size: is required."],
            ["AreaFlat", "course.areas[0].size: must be 3 numbers above 0."],
            ["AreaOff", "course.areas[0].pos: must lie on the stage: x and z from -80 to 80, y from -4 to 36."],
        ], "warnings": []},
    },

    # ------------------------------------------------------------------ the layout hash: every line of its text
    "ok_layout": ok([level("Layout", course=course(kit="python", start={"pos": [0.0004, 0, -0.0006], "yaw": -0.0001}),
                           spawns=[target("animated", (1.25, 1.2, 8), motion="swingLeft", rot=[0, 0.3826834, 0, 0.9238795]),
                                   target("steel", (-1, 0, 7), variant="plate30"),
                                   {"kind": "item", "id": "extref://footlong.base/Item/Target_PopSteelPlate20cm", "pos": [0, 1, 1]}],
                           nodes=[FLOOR,
                                  {"name": "Ramp", "parent": 0, "pos": [2, 0.5, 3], "rot": [0.258819, 0, 0, 0.9659258], "scale": [1, 0.5, 2],
                                   "colliders": [{"shape": "mesh", "mesh": 0}, {"shape": "convexMesh", "mesh": 1}]},
                                  {"name": "Post", "colliders": [{"shape": "sphere", "radius": 0.25, "center": [0, 1, 0]},
                                                                 {"shape": "capsule", "radius": 0.1, "height": 2, "axis": 2}]},
                                  {"name": "Lamp", "light": {"type": "point"}}])]),

    # ------------------------------------------------------------------ the course targets
    "ok_targets": ok([course_level("Targets", spawns=[
        target("paper"),
        target("paper", variant="tuxedo"),
        target("noShoot", (1, 1.2, 9)),
        target("animated", motion="swingRight", on="steel down"),
        target("animated", variant="full"),
        target("steel", (0, 0, 7), variant="pepperMini", send="steel down"),
        target("spinner", variant="plateRack8"),
        target("plateRack"),
        target("plinth", variant="right", send="held", sendOff="let go"),
        target("climb", variant="short"),
        target("paper", (2, 1.2, 8), rides=0),
        {"kind": "item", "id": "extref://footlong.base/Item/Target_PopSteelPlate20cm", "pos": [0, 1, 1]},
    ])]),
    "warn_target_fields": ok([course_level("Fields", spawns=[
        target("paper", motion="slideUp", on="x", send="y", sendOff="z"),
        target("steel", sendOff="z", rides=0),
        target("paper", starts="signal", node=0),
    ])], warnings=[
        "Fields: spawns[0].motion: is only for the type animated, so it is ignored.",
        "Fields: spawns[0].on: is only for the type animated, so it is ignored.",
        "Fields: spawns[0].send: is only for the type steel and plinth, so it is ignored.",
        "Fields: spawns[0].sendOff: is only for the type plinth, so it is ignored.",
        "Fields: spawns[1].sendOff: is only for the type plinth, so it is ignored.",
        "Fields: spawns[1].rides: is only for the type paper, noShoot, and animated, so it is ignored.",
        "Fields: spawns[2].starts: a course target is placed when the course is built, so it does not wait for a signal.",
    ]),
    "warn_target_outside_course": {
        "levels": top([level("Sandbox", spawns=[target("paper"), {"kind": "item", "id": "extref://footlong.base/Item/Target_PopSteelPlate20cm", "pos": [0, 1, 1]}])], version=2),
        "expected": {"error": None, "levels": ["Sandbox"], "skipped": [], "warnings": [
            "Sandbox: spawns[0]: a course target belongs in a course, and this level has none, so it is left out.",
        ]},
    },
    "warn_enemy_in_course": ok([course_level("NoEnemies", spawns=[
        target("paper"),
        {"kind": "enemy", "id": "extref://footlong.base/SosigProfile/SProfile_Greydog_Basic_Melee", "pos": [0, 0, 5]},
    ])], warnings=[
        "NoEnemies: spawns[1]: a course has no enemies, so the spawn is left out.",
    ]),
    "skips_targets": {
        "levels": top([
            course_level("Good", spawns=[target("paper")]),
            course_level("NoType", spawns=[{"kind": "courseTarget", "pos": [0, 0, 0]}]),
            course_level("TypeBad", spawns=[target("bullseye")]),
            course_level("VariantBad", spawns=[target("paper", variant="round")]),
            course_level("VariantOfOther", spawns=[target("steel", variant="tuxedo")]),
            course_level("MotionBad", spawns=[target("animated", motion="popUp")]),
            course_level("OnEmpty", spawns=[target("animated", on=" ")]),
            course_level("OnLong", spawns=[target("animated", on="s" * 41)]),
            course_level("OnBadChars", spawns=[target("animated", on="go!")]),
            course_level("SendNumber", spawns=[target("steel", send=5)]),
            course_level("RidesFar", spawns=[target("paper", rides=3)]),
            course_level("RidesHalf", spawns=[target("animated", rides=0.5)]),
        ], version=2, minReader=2),
        "expected": {"error": None, "levels": ["Good"], "skipped": [
            ["NoType", "spawns[0].type: is required."],
            ["TypeBad", "spawns[0].type: must be one of paper, noShoot, animated, steel, spinner, plateRack, plinth, or climb."],
            ["VariantBad", "spawns[0].variant: must be one of full, diagonalLeft, diagonalRight, halfLeft, halfRight, halfUp, or tuxedo."],
            ["VariantOfOther", "spawns[0].variant: must be one of popper, popperMini, plate20, plate30, pepper, or pepperMini."],
            ["MotionBad", "spawns[0].motion: must be one of slideUp, slideLeft, slideRight, swingLeft, or swingRight."],
            ["OnEmpty", "spawns[0].on: must be a signal's name: 1 to 40 letters, digits, spaces, hyphens, or underscores."],
            ["OnLong", "spawns[0].on: must be a signal's name: 1 to 40 letters, digits, spaces, hyphens, or underscores."],
            ["OnBadChars", "spawns[0].on: must be a signal's name: 1 to 40 letters, digits, spaces, hyphens, or underscores."],
            ["SendNumber", "spawns[0].send: must be text."],
            ["RidesFar", "spawns[0].rides: the level has no node 3."],
            ["RidesHalf", "spawns[0].rides: must be a whole number."],
        ], "warnings": []},
    },
}
