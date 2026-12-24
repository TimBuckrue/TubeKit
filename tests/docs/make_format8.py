"""Writes the item packages of the pictures of TubeKit 4 Weenies' format 8 pages, made up in code, never game data:

  tests\\docs\\shotmod\\items\\skins\\   Rail Kit's Red Stripe (docs\\weenies\\item-gun-skin.md): a skin of G17Gen3 whose
                                      material G17Gen3 is overlaid with tex\\red_stripe.f45t, a red stripe across a clear
                                      texture, 512 x 512, DXT5 with every mip
  tests\\docs\\shotmod\\items\\gameparts\\  Rail Kit's Prop (docs\\weenies\\item-game-part.md): the Prop starter's brown box Body
                                      with the node Game Part at (0, 0.08, 0) drawing the slide of G17Gen3

The suites docs-skins and docs-parts (tests\\docs\\shotmod\\src\\SelfTestDocsSkins.cs) read them.

    python tests\\docs\\make_format8.py
"""
import importlib.util
import json
import os
import shutil

HERE = os.path.dirname(os.path.abspath(__file__))
SKINS = os.path.join(HERE, "shotmod", "items", "skins")
PARTS = os.path.join(HERE, "shotmod", "items", "gameparts")
SIZE = 512
STRIPE = (200, 30, 30)


def _skins():
    """the skin tests' make_package.py, by its path, for its DXT5 writer"""
    spec = importlib.util.spec_from_file_location("tubekit_skins_make_package", os.path.join(HERE, "..", "skins", "make_package.py"))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def stripe_pixels():
    """rows of (r, g, b, a), row 0 at the top: a red stripe across the middle, clear elsewhere"""
    return [[STRIPE + (255,) if SIZE * 0.4 <= y < SIZE * 0.52 else (0, 0, 0, 0) for _ in range(SIZE)] for y in range(SIZE)]


SKIN_ITEMS = {
    "format": "tubekit.items",
    "version": 8,
    "minReader": 1,
    "producer": "make_format8.py",
    "source": "Rail Kit 1.0.0 by yourname",
    "items": [],
    "skins": [
        {"id": "RedStripe", "name": "Red Stripe", "items": ["G17Gen3"],
         "materials": [{"material": "G17Gen3", "base": "tex/red_stripe.f45t"}]},
    ],
}

PART_ITEMS = {
    "format": "tubekit.items",
    "version": 8,
    "minReader": 8,
    "producer": "make_format8.py",
    "source": "Rail Kit 1.0.0 by yourname",
    "materials": [{"id": "Prop_Body", "color": [0.55, 0.42, 0.3], "roughness": 0.7}],
    "items": [
        {"id": "Prop", "kind": "prop", "name": "Prop", "mass": 0.6,
         "nodes": [{"name": "Body", "pos": [0, 0.04, 0], "scale": [0.12, 0.08, 0.18], "primitive": "cube", "materials": ["Prop_Body"],
                    "colliders": [{"shape": "box", "size": [1, 1, 1]}]},
                   {"name": "Game Part", "pos": [0, 0.08, 0], "gamePart": {"item": "G17Gen3", "part": "G17Gen3_Slide"}}],
         "grab": {"points": [{"name": "Grip", "node": "Body", "copyFrom": "LootItem_JuiceGlass"}]},
         "vendo": {"name": "Prop", "type": "misc", "folders": ["game:ToolsAndToys"], "description": "A box with the slide of a Glock 17 on it."}},
    ],
}


def write(name, data, root):
    p = os.path.join(root, *name.split("/"))
    os.makedirs(os.path.dirname(p), exist_ok=True)
    with open(p, "wb") as f:
        f.write(data if isinstance(data, bytes) else data.encode("utf-8"))


def main():
    for d in (SKINS, PARTS):
        if os.path.isdir(d):
            shutil.rmtree(d)
    write("tex/red_stripe.f45t", _skins().f45t_dxt5(stripe_pixels()), SKINS)
    write("items.json", json.dumps(SKIN_ITEMS, indent=2) + "\n", SKINS)
    write("items.json", json.dumps(PART_ITEMS, indent=2) + "\n", PARTS)
    print("wrote the docs' Red Stripe skin and Prop with a game part")


if __name__ == "__main__":
    main()
