"""Turns the Grip of TestForegrip and TestMug in tests\\handgrips\\mod\\items\\items.json as TubeKit for Unity's Turn as the
Game's turns them: from the game item's hand sheet, with the same rule (python\\tubekit_py\\handsheet.py game_turn, which
tests\\hands\\test_handsheet.py holds to src\\Items\\Backend\\Hands\\HandGrabTurn.cs). The foregrip is an attachment, its
attach point RailPoint at its root, so its Grip takes the game's foregrip's grab point from its attach point. The mug is a
prop, so its Grip takes the game's coffee mug's grab point in its root's frame. Only the turns change: the places stay.

The hand sheets are your own game's (Read Hands, or tubekit.py hands), never committed:

    python tests\\handgrips\\turn_grips.py --hands unity\\DevProject\\UserSettings\\TubeKit\\hands
    python tests\\handgrips\\turn_grips.py --hands <folder> --check     exit 1 when items.json is not what this writes
"""
import argparse
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "python"))
from tubekit_py import handsheet as H  # noqa: E402

ITEMS = os.path.join(HERE, "mod", "items", "items.json")
# each test item, the game item its Grip copies, and the item's own attach point in its root's frame (None for a prop)
GRIPS = [("TestForegrip", "Foregrip_KVertForegrip", {"pos": [0.0, 0.0, 0.0], "rot": [0.0, 0.0, 0.0, 1.0]}),
         ("TestMug", "LootItem_CoffeeMug", None)]


def turn(hands, game, own_attach):
    """the Grip's turn from the game item's hand sheet: its first grab point, as Copy Point empty takes it"""
    r = H.read_item_file(os.path.join(hands, game + H.ITEM_SUFFIX))
    if r.get("error"):
        raise SystemExit(f"{game}: the hand sheet does not read: {r['error']} Read Hands for it first.")
    g = r["item"]["grabPoints"][0]
    if own_attach is not None and not g["attachKnown"]:
        raise SystemExit(f"{game}: the hand sheet is older than Turn as the Game's on an attachment. Read Hands again.")
    _, rot = H.game_turn(g, own_attach)
    return [round(x, 6) + 0.0 for x in rot]


def rewrite(text, item, rot):
    """the rot of the item's Grip, in the file's own text"""
    start = text.index('"id": "' + item + '"')
    m = re.compile(r'(\{ "name": "Grip", "pos": \[[^\]]*\], "rot": )\[[^\]]*\]').search(text, start)
    if m is None:
        raise SystemExit(f"{item}: no Grip with a rot in items.json")
    nums = ", ".join(("%.6f" % x).rstrip("0").rstrip(".") if x != 0 else "0" for x in rot)
    return text[:m.start()] + m.group(1) + "[" + nums + "]" + text[m.end():]


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--hands", required=True, help="the folder of your hand sheets")
    ap.add_argument("--check", action="store_true")
    a = ap.parse_args(argv)
    with open(ITEMS, encoding="utf-8") as f:
        old = f.read()
    new = old
    for item, game, own in GRIPS:
        rot = turn(a.hands, game, own)
        new = rewrite(new, item, rot)
        print(f"{item}: Grip turned {rot}, from {game}")
    json.loads(new)
    if a.check:
        if new != old:
            print("items.json is not what turn_grips.py writes. Run it without --check.")
            return 1
        print("items.json is current.")
        return 0
    if new != old:
        with open(ITEMS, "w", encoding="utf-8", newline="\n") as f:
            f.write(new)
    print("items.json " + ("written." if new != old else "was already current."))
    return 0


if __name__ == "__main__":
    sys.exit(main())
