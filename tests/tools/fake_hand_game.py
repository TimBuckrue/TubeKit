"""A stand-in for the game in the tests of `tubekit.py hands`. It reads the switches the runner passes
(-tubekit-hand-sheet <folder>, -tubekit-hand-gloves <IDs>, -tubekit-hand-items <IDs>) and, as FAKE_HANDS_MODE says:

  write    copies the sample hand sheet of tests\\hands\\vectors: its hand models with their maps, and the sample item for each asked ID
           that the vectors have, with one problem line for each other ID, then writes a complete hand.json
  cut      writes a hand.json that is not finished
  broken   as write, with the sample item's file damaged

It also writes its arguments to <folder>\\fake_args.json. With -tubekit-item-sheet it also writes the item sheets as
fake_item_game.py does (FAKE_ITEMS_MODE)."""
import json
import os
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fake_item_game  # noqa: E402

VECTORS = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "hands", "vectors")


def arg(args, name):
    return args[args.index(name) + 1] if name in args and args.index(name) + 1 < len(args) else None


def main():
    args = sys.argv[1:]
    mode = os.environ.get("FAKE_HANDS_MODE", "write")
    out = arg(args, "-tubekit-hand-sheet")
    items = [i for i in (arg(args, "-tubekit-hand-items") or "").split(",") if i]
    os.makedirs(out, exist_ok=True)
    with open(os.path.join(out, "fake_args.json"), "w", encoding="utf-8") as f:
        json.dump(args, f)
    with open(os.path.join(VECTORS, "hand.json"), encoding="utf-8") as f:
        sheet = json.load(f)
    for m in sheet["models"]:
        shutil.copyfile(os.path.join(VECTORS, m["file"]), os.path.join(out, m["file"]))
    for f in os.listdir(VECTORS):
        if f.endswith(".hand.png"):
            shutil.copyfile(os.path.join(VECTORS, f), os.path.join(out, f))
    known = {it["id"]: it for it in sheet["items"]}
    sheet["items"], sheet["problems"] = [], []
    for i in items:
        if i not in known:
            sheet["problems"].append(f"{i}: the game has no item {i}")
            continue
        dst = os.path.join(out, known[i]["file"])
        shutil.copyfile(os.path.join(VECTORS, known[i]["file"]), dst)
        if mode == "broken":
            with open(dst, "w", encoding="utf-8") as f:
                f.write('{"format": "tubekit.handitem", "version": 1}')
        sheet["items"].append(known[i])
    sheet["complete"] = mode != "cut"
    with open(os.path.join(out, "hand.json"), "w", encoding="utf-8") as f:
        json.dump(sheet, f)
    fake_item_game.write_items(args, os.environ.get("FAKE_ITEMS_MODE", "write"))
    return 0


if __name__ == "__main__":
    sys.exit(main())
