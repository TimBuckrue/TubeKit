"""A stand-in for the game in the tests of `tubekit.py templates`. It reads the switches the runner passes
(-tubekit-template-sheets <folder> -tubekit-template-ids <IDs>) and, as FAKE_SHEETS_MODE says:

  write    copies the sample sheet of each asked ID that tests\\sheets\\vectors has, writes one line for each other ID,
           and writes a complete templates.json, then exits 0
  cut      writes a templates.json that is not finished, then exits 0
  broken   writes the sheets, one of them damaged, and a complete templates.json

It also writes its arguments to <folder>\\fake_args.json. With -tubekit-item-sheet it also writes the item sheets as
fake_item_game.py does (FAKE_ITEMS_MODE)."""
import json
import os
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fake_item_game  # noqa: E402

VECTORS = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "sheets", "vectors")


def arg(args, name):
    return args[args.index(name) + 1] if name in args and args.index(name) + 1 < len(args) else None


def main():
    args = sys.argv[1:]
    mode = os.environ.get("FAKE_SHEETS_MODE", "write")
    out = arg(args, "-tubekit-template-sheets")
    ids = [i for i in (arg(args, "-tubekit-template-ids") or "").split(",") if i]
    os.makedirs(out, exist_ok=True)
    with open(os.path.join(out, "fake_args.json"), "w", encoding="utf-8") as f:
        json.dump(args, f)
    sheets, problems = [], []
    for i in ids:
        src = os.path.join(VECTORS, i + ".template.json")
        if not os.path.isfile(src):
            problems.append(f"{i}: the game has no item {i}. Name a game item's ID as the template")
            continue
        dst = os.path.join(out, i + ".template.json")
        shutil.copyfile(src, dst)
        if mode == "broken" and not sheets:
            with open(dst, "w", encoding="utf-8") as f:
                f.write('{"format": "tubekit.template", "version": 1}')
        with open(src, encoding="utf-8") as f:
            kind = json.load(f)["kind"]
        sheets.append({"id": i, "kind": kind, "file": i + ".template.json"})
    data = {"format": 1, "kind": "tubekit-template-sheets", "tubekit": "1.0.0", "retubed": "0.2.14", "game": "v200596",
            "unity": "6000.3.3f1", "written": "2026-12-16T00:00:00Z", "asked": ids, "sheets": sheets,
            "problems": problems, "complete": mode != "cut"}
    with open(os.path.join(out, "templates.json"), "w", encoding="utf-8") as f:
        json.dump(data, f)
    fake_item_game.write_items(args, os.environ.get("FAKE_ITEMS_MODE", "write"))
    return 0


if __name__ == "__main__":
    sys.exit(main())
