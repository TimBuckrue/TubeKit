"""A stand-in for the game in the tests of `tubekit.py items` and of --item-sheets. It reads the item sheet's switches
the runner passes (-tubekit-item-sheet <folder>, -tubekit-item-ids <IDs>, -tubekit-item-no-textures) and, as
FAKE_ITEMS_MODE says:

  write    copies the sample item of tests\\itemsheet\\vectors for each asked ID it has (its meshes, and its pictures
           unless they are left out), with one problem line for each other ID, then writes a complete itemsheet.json
  cut      writes an itemsheet.json that is not finished
  broken   as write, with the sample item's first mesh file damaged

It writes its arguments to <folder>\\fake_item_args.json. fake_hand_game.py and fake_sheet_game.py call write_items()
when the run asks for item sheets too, so one start of the stand-in writes both."""
import json
import os
import shutil
import sys

VECTORS = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "itemsheet", "vectors")


def arg(args, name):
    return args[args.index(name) + 1] if name in args and args.index(name) + 1 < len(args) else None


def write_items(args, mode):
    """the item sheets the switches ask for, or nothing when they ask for none"""
    out = arg(args, "-tubekit-item-sheet")
    if out is None:
        return
    ids = [i for i in (arg(args, "-tubekit-item-ids") or "").split(",") if i]
    os.makedirs(out, exist_ok=True)
    with open(os.path.join(out, "fake_item_args.json"), "w", encoding="utf-8") as f:
        json.dump(args, f)
    with open(os.path.join(VECTORS, "itemsheet.json"), encoding="utf-8") as f:
        run = json.load(f)
    known = {it["id"]: it for it in run["items"]}
    run["asked"], run["items"], run["problems"] = ids, [], []
    pictures = "-tubekit-item-no-textures" not in args
    for i in ids:
        if i not in known:
            run["problems"].append(f"{i}: the game has no item {i}")
            continue
        for f in os.listdir(VECTORS):
            if f.startswith(i + ".") and f != "itemsheet.json" and (pictures or not f.endswith(".item.png")):
                shutil.copyfile(os.path.join(VECTORS, f), os.path.join(out, f))
        if not pictures:
            path = os.path.join(out, i + ".item.json")
            with open(path, encoding="utf-8") as f:
                doc = json.load(f)
            for m in doc["materials"]:
                m["baseMap"] = None
            with open(path, "w", encoding="utf-8") as f:
                json.dump(doc, f)
        if mode == "broken":
            with open(os.path.join(out, i + ".0.itemmesh"), "wb") as f:
                f.write(b"TKHM")
        run["items"].append(known[i])
    run["complete"] = mode != "cut"
    with open(os.path.join(out, "itemsheet.json"), "w", encoding="utf-8") as f:
        json.dump(run, f)


def main():
    write_items(sys.argv[1:], os.environ.get("FAKE_ITEMS_MODE", "write"))
    return 0


if __name__ == "__main__":
    sys.exit(main())
