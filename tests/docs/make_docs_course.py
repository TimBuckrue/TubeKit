"""Writes the course of the course page's game pictures (docs\\weenies\\level-course.md): one item package in the docs
shot mod, tests\\docs\\shotmod\\items\\course, with Yard as make_docs_levels.py writes it made a course as the page's
steps 1 to 7 make it: the pack Rail Kit Courses, three paper targets (the third with a hard cover), the plate that
sends "plate down", the slider that waits for it, an area at the start, and a stop button. The suite docs-course
(SelfTestDocsCourse.cs) loads it, for its run only.

    python tests\\docs\\make_docs_course.py
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import make_docs_levels as yard  # noqa: E402

FOLDER = os.path.join(yard.ITEMS, "course")
FACE = [0, 1, 0, 0]


def target(ttype, pos, **extra):
    t = {"kind": "courseTarget", "type": ttype, "pos": list(pos), "rot": FACE}
    t.update(extra)
    return t


def level():
    lv = yard.level(False)
    lv["id"] = "ShortCourse"
    lv["name"] = "Rail Kit Short Course"
    lv["description"] = "Three paper targets, a plate, and a slider the plate starts."
    lv.pop("picture", None)
    lv.pop("vendo", None)
    lv["nodes"] = yard.nodes(False)
    lv["course"] = {"pack": "Rail Kit Courses", "medals": [2810, 4220, 5620], "start": {"pos": [0, 0, 0]},
                    "stops": [{"pos": [1.3, 1.0, 1.2]}], "areas": [{"pos": [0, 1.5, 0], "size": [3, 3, 3]}]}
    lv["spawns"] = [
        target("paper", (-2, 1.3, 8)),
        target("paper", (0, 1.3, 8)),
        target("paper", (2, 1.3, 8), variant="halfLeft"),
        target("steel", (-3.5, 0, 7), variant="plate20", send="plate down"),
        target("animated", (3.5, 1.3, 9), on="plate down"),
    ]
    return lv


def write():
    os.makedirs(FOLDER, exist_ok=True)
    items = yard.items_json()
    items["producer"] = "tests\\docs\\make_docs_course.py"
    items["source"] = "TubeKit 4 Weenies, the course page"
    levels = {"format": "tubekit.levels", "version": 2, "minReader": 2, "producer": "tests\\docs\\make_docs_course.py", "levels": [level()]}
    for name, data in (("items.json", items), ("levels.json", levels)):
        with open(os.path.join(FOLDER, name), "w", encoding="utf-8", newline="\n") as f:
            json.dump(data, f, indent=1)
            f.write("\n")
    return FOLDER


if __name__ == "__main__":
    print("wrote " + write())
