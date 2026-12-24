"""The kinds of a level's spawns (python\\tubekit_py\\levelfeatures\\spawns.py): one module each, beside this file,
found by themselves. Each follows its C# kind (src\\Levels\\Features\\<Feature>\\<Name>SpawnKind.cs) rule by rule, with
the same messages. A module has:

    WORD = "item"                 the kind's word in levels.json
    LABEL = "Item"                its name a maker reads
    ORDER = 100                   its C# Order
    def read(r, v, p, s)          its fields of one spawn into s["parts"]: raise Mistake for a broken file, or call
                                  r.warn and return False to leave only this spawn out. True when read
    def check(r, lv, mine)        optional: its checks of every spawn of this kind in the level, after the last node
    def digest(s)                 what it read, as its C# Digest writes it
"""
import importlib
import os
import pkgutil
import struct


def num(x):
    """a number as the offline test's digest writes it: a float of 32 bits, rounded to 5 places, no trailing zeros"""
    v = round(struct.unpack("<f", struct.pack("<f", float(x)))[0], 5)
    if v == 0:
        return "0"
    return ("%.5f" % v).rstrip("0").rstrip(".")


def is_content_id(s):
    """a full content ID as a spawn names it, as SpawnsFeature.IsContentId: extref:// and something after it, no space at
    either end, no control character. Spaces inside are the game's own ("extref://footlong.base/Sosig Spawn Gun")"""
    if not isinstance(s, str) or not s.startswith("extref://") or len(s) <= 9:
        return False
    if s[-1] == " " or s[9] == " ":
        return False
    return all(c >= " " for c in s)


def vec(a):
    return "(" + " ".join(num(x) for x in a) + ")"


def _load():
    here = os.path.dirname(os.path.abspath(__file__))
    mods = [importlib.import_module("." + m.name, __name__) for m in pkgutil.iter_modules([here]) if not m.name.startswith("_")]
    words, orders = set(), {}
    for m in mods:
        if m.WORD in words:
            raise ValueError("two kinds of spawn have the word " + m.WORD)
        if m.ORDER in orders:
            raise ValueError("the kinds of spawn %s and %s have the same ORDER %d" % (orders[m.ORDER], m.WORD, m.ORDER))
        words.add(m.WORD)
        orders[m.ORDER] = m.WORD
    return sorted(mods, key=lambda m: (m.ORDER, m.WORD))


# every kind, in their order (ORDER, then WORD)
ALL = _load()


def of(word):
    """the kind of this word, or None"""
    for m in ALL:
        if m.WORD == word:
            return m
    return None
