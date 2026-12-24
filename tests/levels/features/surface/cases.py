"""The vectors of the level feature "surface" (make_vectors.py writes them into tests\\levels\\vectors\\surface).

A decal is an ordinary mesh node, so a level with one reads as any level: the feature adds no field and no rule.
"""
from make_vectors import FLOOR, level, top

DECAL = {"name": "Decal Projector", "primitive": "quad", "materials": ["Gray"], "pos": [0, 0.002, 0], "rot": [0.70710678, 0, 0, 0.70710678]}

CASES = {
    "ok_decal_node": {
        "levels": top([level("Yard", nodes=[FLOOR, DECAL])], version=2),
        "expected": {"error": None, "levels": ["Yard"], "skipped": [], "warnings": []},
    },
}
