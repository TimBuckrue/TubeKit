"""The level feature "navigation": where enemies can walk, built in the game from the level's colliders.

It follows src\\Levels\\Features\\Navigation\\NavigationFeature.cs rule by rule. A level's field "navigation" is true or
false, default true, so a level of format 1 reads as true.
"""
from ..itempkg import _opt_bool

NAME = "navigation"
ORDER = 200


def read_level(r, v, lv):
    lv["parts"][NAME] = {"on": _opt_bool(v, "navigation", "navigation", True)}


def digest(lv):
    return "on" if lv["parts"][NAME]["on"] else "off"
