"""The level features of the level file validator (python\\tubekit_py\\levelpkg.py): one module each, beside this file.

Each follows its C# reader (src\\Levels\\Features\\<Name>\\<Name>Feature.cs) rule by rule, with the same messages.
docs\\LEVEL_FEATURES.md says how to add one. A module has:

    NAME = "navigation"          the feature's name, as its C# Name says it
    ORDER = 200                  its C# Order: the features run in this order, never the list's
    def read_level(r, v, lv)     its fields of a level, after the level's own fields and before its nodes
    def read_node(r, v, p, index, lv, n)   its fields of a node, after the node's own fields
    def check_level(r, lv)       its checks of the whole level, after the last node
    def digest(lv)               what it read of a level as one text, as its C# Digest writes it, or None
    def digest_node(n)           the same for a node, or None

Every function is optional. A mistake raises itempkg.Mistake(path, what): the level is left out with the message.
r.warn(path, what) adds a warning and the level is read. Parts go into lv["parts"][NAME] and n["parts"][NAME].
"""
import importlib

# one line per feature, sorted by name
NAMES = [
    "course",
    "lighting",
    "motion",
    "navigation",
    "particles",
    "spawns",
    "surface",
]


def _load():
    mods = [importlib.import_module("." + name, __name__) for name in NAMES]
    seen, orders = set(), {}
    for m in mods:
        if m.NAME in seen:
            raise ValueError("two level features are named " + m.NAME)
        if m.ORDER in orders:
            raise ValueError("the level features %s and %s have the same ORDER %d" % (orders[m.ORDER], m.NAME, m.ORDER))
        seen.add(m.NAME)
        orders[m.ORDER] = m.NAME
    return sorted(mods, key=lambda m: (m.ORDER, m.NAME))


# every feature, in the order they run (ORDER, then NAME)
ALL = _load()


def call(hook, *args):
    """runs one hook of every feature that has it, in order"""
    for m in ALL:
        fn = getattr(m, hook, None)
        if fn is not None:
            fn(*args)
