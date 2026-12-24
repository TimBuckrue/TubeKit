"""The vectors of the level feature "navigation" (make_vectors.py writes them into tests\\levels\\vectors\\navigation)."""
from make_vectors import FLOOR, level, top

CASES = {
    # a level of format 1 has no field: navigation is on
    "ok_format1_on": {
        "levels": top([level("Yard")]),
        "expected": {"error": None, "levels": ["Yard"], "skipped": [], "warnings": []},
    },
    "ok_on": {
        "levels": top([level("Yard", navigation=True)], version=2),
        "expected": {"error": None, "levels": ["Yard"], "skipped": [], "warnings": []},
    },
    "ok_off": {
        "levels": top([level("Yard", navigation=False), level("Null", navigation=None, nodes=[FLOOR])], version=2),
        "expected": {"error": None, "levels": ["Yard", "Null"], "skipped": [], "warnings": []},
    },
    "skips": {
        "levels": top([level("Good", navigation=False), level("Text", navigation="no"), level("Number", navigation=0)], version=2),
        "expected": {"error": None, "levels": ["Good"], "skipped": [
            ["Text", "navigation: must be true or false."],
            ["Number", "navigation: must be true or false."],
        ], "warnings": []},
    },
}
