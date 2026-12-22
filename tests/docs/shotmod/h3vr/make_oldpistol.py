"""The converter's output for the docs' first-game mod "OldPistol": a pistol, its magazine, and its round, made up and
converted by TubeKit's own converter, for the picture convert-guns-rows (docs\\weenies\\convert-guns.md).

    python tests\\docs\\shotmod\\h3vr\\make_oldpistol.py            writes tests\\docs\\shotmod\\h3vr\\OldPistol
    python tests\\docs\\shotmod\\h3vr\\make_oldpistol.py <folder>   writes there (the test compares the two)

A first-game mod is a set of Unity 5.6 asset bundles, and nothing here can write one. So the mod is made the way the
converter's own tests make theirs (tests\\import\\test_arms_convert.py): made-up Unity objects fed to the layers above
the file reader (tests\\import\\_support.py). Above that seam everything is the real converter: Converter.run, as
`tubekit.py convert` runs it for TubeKit > Import > H3VR Mod..., picks the templates, binds the parts, writes the
package, report.json (the window's rows), HANDWORK.md (Hand Work), and choices.json (the row's templates). Only the
reading of the bundles is replaced, by the made-up prefabs, and there are no template sheets, as in a new project.

The folder is what the converter writes into its out folder. DocShots' "import" setup (DocShotsHands.cs) imports it
into the project as the window does after the converter has run, and shows its rows.
"""
import os
import shutil
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tests", "import"))
sys.dont_write_bytecode = True

import _support  # noqa: E402  (puts python\ on the path)
import test_arms_convert as fakes  # noqa: E402  (the converter tests' made-up first-game prefabs)

from tubekit_py import arms as A  # noqa: E402
from tubekit_py import recipe as R  # noqa: E402
from tubekit_py.convert import Converter, Opened  # noqa: E402
from tubekit_py.unity import level as L  # noqa: E402

MOD = "OldPistol"
NAMES = {"Pistol": "OldPistol", "Mag": "OldPistolMagazine", "Cartridge": "OldPistolRound"}
# what files the folder keeps: the converter's own outputs, less the ones that hold a time or a version
KEEP = ("items.json", "report.json", "HANDWORK.md", "choices.json", "tubekit.origin.json")


class _Source:
    """the made-up prefabs where the converter expects an opened bundle: its files, and a level of each"""

    def __init__(self, files):
        self.files = files
        self.unity_version = "5.6.7f1"
        self._level = L.Level(files)

    def level(self, name):
        return self._level


class _DocsConverter(Converter):
    """the real converter, with the opening of the mod's bundles replaced by the made-up prefabs"""

    def __init__(self, recipe, out, files):
        super().__init__(recipe, out, log=lambda *_: None)
        self._files = files

    def open(self, src):
        if src.id not in self.opened:
            self.opened[src.id] = Opened(src, [_Source(self._files)])
        return self.opened[src.id]


def build():
    """the made-up mod: the converter tests' pistol (a G-pistol family, striker fired), its 17-round magazine, and a
    9x19 round, each renamed for the docs"""
    b = _support.Prefabs()
    roots = {"Pistol": fakes.pistol(b, family=39, hammer=False), "Mag": fakes.magazine(b, family=39, capacity=17)}
    rnd, live, spent = fakes.cartridge(b, number=18)
    roots["Cartridge"] = rnd
    for k, g in roots.items():
        b.f.objects[g].read_typetree()["m_Name"] = NAMES[k]
    # made-up meshes have no vertices: the round's bounds are given, a 9x19 round (the test's own numbers for one)
    bounds = {spent: [-0.0049, -0.0049, -0.0095, 0.0049, 0.0049, 0.0095],
              live: [-0.0049, -0.0049, -0.0095, 0.0049, 0.0049, 0.0145]}
    return b.finish(), bounds


def make(out):
    files, bounds = build()
    old = A._subtree_bounds
    A._subtree_bounds = lambda lv, cache, g, root: bounds.get(g)
    work = out + ".work"
    shutil.rmtree(work, ignore_errors=True)
    try:
        os.makedirs(work)
        # the recipe the window writes for a first-game mod (H3vrConvert.Recipe), with the three prefabs named
        doc = {"format": "tubekit.recipe", "version": 1, "name": MOD,
               "sources": [{"id": "mod", "mod": "C:/H3VRMods/" + MOD, "own": True}],
               "items": [{"source": "mod", "prefab": n} for n in NAMES.values()]}
        rc = R.parse(doc, work, "recipe.json")
        cv = _DocsConverter(rc, os.path.join(work, "items"), files)
        cv.run()
        shutil.rmtree(out, ignore_errors=True)
        os.makedirs(out)
        for f in sorted(os.listdir(os.path.join(work, "items"))):
            src = os.path.join(work, "items", f)
            if os.path.isfile(src) and (f in KEEP or f.endswith(".bin")):
                with open(src, "rb") as fh:
                    data = fh.read()
                if f == "report.json":
                    data = _stable_report(data)
                with open(os.path.join(out, f), "wb") as fh:
                    fh.write(data)
    finally:
        A._subtree_bounds = old
        shutil.rmtree(work, ignore_errors=True)
    return out


def _stable_report(data):
    """report.json less what changes from run to run: the seconds the run took"""
    import json
    rep = json.loads(data.decode("utf-8"))
    rep.pop("seconds", None)
    return (json.dumps(rep, indent=2, ensure_ascii=False) + "\n").encode("utf-8")


if __name__ == "__main__":
    target = os.path.abspath(sys.argv[1]) if len(sys.argv) > 1 else os.path.join(HERE, MOD)
    print("wrote " + make(target))
