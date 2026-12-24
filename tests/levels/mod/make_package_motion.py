"""Writes the item package of the level feature "motion"'s suite (tests\\levels\\mod\\package_motion): items.json with
the two materials the levels name, and levels.json with "Test Motion Yard" (the suite levels-motion,
SelfTestLevelMotion.cs) and "Test Signal Yard" (the suite levels-signals, SelfTestLevelSignals.cs). They are the vector
cases ok_yard and ok_examples of tests\\levels\\features\\motion\\cases.py, so all three readers read them in the
offline test. The suites name the same values.

    python tests\\levels\\mod\\make_package_motion.py
"""
import importlib.util
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
LEVELS_TESTS = os.path.normpath(os.path.join(HERE, ".."))
OUT = os.path.join(HERE, "package_motion")


def cases():
    sys.path.insert(0, LEVELS_TESTS)
    spec = importlib.util.spec_from_file_location("motion_cases", os.path.join(LEVELS_TESTS, "features", "motion", "cases.py"))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def write_all():
    c = cases()
    items = {"format": "tubekit.items", "version": 1, "producer": "make_package_motion", "source": "TubeKit's motion test",
             "materials": [{"id": "Gray", "color": [0.5, 0.5, 0.5]}, {"id": "Steel", "color": [0.4, 0.4, 0.42], "roughness": 0.3, "metal": 1.0}],
             "items": []}
    levels = {"format": "tubekit.levels", "version": 2, "minReader": 2, "producer": "make_package_motion", "levels": [c.YARD, c.EXAMPLES]}
    os.makedirs(OUT, exist_ok=True)
    for name, data in (("items.json", items), ("levels.json", levels)):
        with open(os.path.join(OUT, name), "w", encoding="utf-8", newline="\n") as f:
            json.dump(data, f, indent=1)
            f.write("\n")
    for rel, data in c.SOUND_FILES.items():
        path = os.path.join(OUT, *rel.split("/"))
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "wb") as f:
            f.write(data)


if __name__ == "__main__":
    write_all()
    print("wrote " + OUT)
