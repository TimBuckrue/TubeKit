"""TubeKit's tools for making a RETUBED mod. Run them with the Python that comes with RETUBED:

    C:\\RETUBED\\app\\python\\python.exe tubekit.py <command> [options]

Commands (run them in your mod's folder, the one with tubekit.json, or give --project):

  new <folder> [--name "My Mod"] [--author yourname] [--guid yourname.mymod] [--sounds]
        copies TubeKit's project template into a new folder and fills in the names. --sounds makes it a sound mod:
        items\\sounds.json and items\\sounds, shipped with the mod (docs\\SOUNDS.md)
  unity-new <folder> [--name "My Mod"] [--package <folder>] [--embed]
        makes a Unity project for TubeKit for Unity: URP, the package, the Unity version, and a .gitignore
  unity-update <project> [--yes]
        finds the copies of TubeKit for Unity in a Unity project and an old line in its manifest, asks, and moves the
        project onto TubeKit for Unity beside these tools (Update Unity Project.cmd runs it)
  unity-use <project> [--package <folder>] [--old <folder>]
        moves a Unity project onto TubeKit for Unity beside these tools: TubeKit's line in Packages\\manifest.json,
        then the old copy at --old, inside the project, to the Recycle Bin
  build [--release] [--install]
        compiles the mod with RETUBED's own compiler. --install copies it into RETUBED to try it
  install [--release]
        copies the last build into RETUBED (the game must be closed)
  package [--out <folder>]
        builds the release and makes the players' zip in dist, checked, and installed once as a test
  release-check
        asks GitHub (one request) for the latest release of tubekit.json's "github" repository and says whether
        RETUBED's Mods page would offer it to players, and whether its zip is the one in dist
  generate
        writes obj\\ModInfo.cs and obj\\AssemblyInfo.cs from tubekit.json (the .csproj runs this)
  test [--suite <name>] [--mod <folder, zip, or DLL>] [--also <mod>]... [--timeout S] [--out <folder>]
        starts the game on the desktop with a private set of mods, runs one self-test suite, and says pass or fail.
        Without --mod it builds the project and tests that build
  test-kit [--only settings,vendo] [--tubekit <TubeKit.dll>]
        TubeKit's own module tests (tests\\<module>\\mod in TubeKit's repository), one table
  kit-install [--tubekit <TubeKit.dll>] | kit-package [--out <folder>]
        TubeKit's repository only: installs TubeKit (DLL, python, tools) into RETUBED, or makes its players' zip
  content [--out <folder>] [--no-mods] [--no-prefabs] [--sounds]
        starts the game on the desktop and lists its content IDs (items, VendO folders, levels, mounts, surfaces,
        sound classes, attachment types), one Markdown page per kind, in your user folder. --sounds starts the game
        with sound and lists the game's sounds too, the names sounds.json replaces (docs\\SOUNDS.md)
  templates --ids <ID>,<ID> | --for <package folder> [--out <folder>] [--item-sheets [--items-out <folder>]]
        starts the game on the desktop and writes a sheet of each template: where its parts and points are, and the
        values a package can change (<ID>.template.json and <ID>.md), in your user folder or a Unity project's
        UserSettings\\TubeKit\\templates. --item-sheets also writes each template's item sheet in the same start
  hands [--gloves <ID>,<ID> | all] [--items <ID>,<ID>] [--for <package folder>] [--no-textures] [--out <folder>] [--item-sheets [--items-out <folder>]]
        starts the game on the desktop and writes the hand sheet: the hand's joints, the bare hand and the gloves as
        models with their maps, and each item's grab points and hand shapes (hand.json, hand.md, and a page per item), in your user
        folder or a Unity project's UserSettings\\TubeKit\\hands. --item-sheets also writes each item's item sheet
  items --ids <ID>,<ID> | --for <package folder> [--no-textures] [--out <folder>]
        starts the game on the desktop and writes the item sheet of each game item: its objects, each renderer's mesh,
        each material, and each base map as a picture (<ID>.item.json and <ID>.item.md), in your user folder or a Unity
        project's UserSettings\\TubeKit\\items. It holds the game's art: keep it on your PC
  convert <recipe.json> --out <folder> | inspect <bundle> | find-h3vr | verify <folder>
        TubeKit's converter for content from H3VR (python -m tubekit_py, see docs\\PORTING_H3VR.md)
  campaigns <campaigns.json> [--content <listing>] | campaigns bake <campaigns.json> --campaign <id> --seed <N or random> [--write]
        checks a campaign file as TubeKit reads it (with --content, the names of its loot and enemies against your
        content listing), or bakes a campaign seed into its stages (docs\\CAMPAIGNS.md)
  sounds <sounds.json, or its folder>
        checks a sound replacement file as TubeKit reads it (docs\\SOUNDS.md)

Every command takes --retubed <RETUBED folder> (default: tubekit.json's "retubed", then C:\\RETUBED). Exit status: 0
done or passed, 1 failed or refused, 2 a setup problem (no RETUBED, the game running, a missing file).
"""
import argparse
import os
import re
import shutil
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from tk import kittests, modbuild, runner  # noqa: E402
from tk import package as pkg  # noqa: E402
from tk import retubed as rt  # noqa: E402
from tk.releasecheck import release_check  # noqa: E402
from tk.common import GUID_RX, NAME_PART, SUITE_RX, ToolError, plain_name, read_json, rmtree, write_json  # noqa: E402
from tk.project import Project, template_dir  # noqa: E402


def cmd_new(a):
    src = template_dir()
    if not os.path.isfile(os.path.join(src, "tubekit.json")):
        raise ToolError(f"TubeKit's template is not at {src}.", 2)
    dest = os.path.abspath(a.folder)
    if os.path.exists(dest) and os.listdir(dest):
        raise ToolError(f"{dest} is not empty. Give a new folder.", 2)
    name = a.name or os.path.basename(dest.rstrip("\\/"))
    cls = plain_name(name)
    author = a.author or "yourname"
    if not NAME_PART.match(author):
        raise ToolError("--author: letters, digits, and underscores only.", 2)
    guid = a.guid or f"{author.lower()}.{cls.lower()}"
    if not GUID_RX.match(guid):
        raise ToolError("--guid: letters, digits, dots, hyphens, and underscores, such as yourname.mymod.", 2)
    shutil.copytree(src, dest, dirs_exist_ok=True, ignore=shutil.ignore_patterns("obj", "build", "dist", "bin"))
    for dp, dns, fns in os.walk(dest):
        for f in fns:
            p = os.path.join(dp, f)
            if f.lower().endswith((".cs", ".csproj", ".md", ".cmd")):
                with open(p, encoding="utf-8") as fh:
                    text = fh.read()
                new = text.replace("MyMod", cls)
                if new != text:
                    with open(p, "w", encoding="utf-8", newline="") as fh:
                        fh.write(new)
            if "MyMod" in f:
                os.replace(p, os.path.join(dp, f.replace("MyMod", cls)))
    j = os.path.join(dest, "tubekit.json")
    data = read_json(j)
    data.update(guid=guid, name=name, author=author, assembly=cls)
    data.setdefault("package", {})["name"] = re.sub(r"[^A-Za-z0-9_]", "_", name)
    if a.retubed:
        data["retubed"] = os.path.abspath(a.retubed)
    if getattr(a, "sounds", False):
        # a sound mod: items\sounds.json, read by TubeKit by itself, beside a folder for the sound files, shipped whole.
        # The template's "tubekit", 1.0.0, already reads sounds.json
        data["items"] = "items"
        os.makedirs(os.path.join(dest, "items", "sounds"), exist_ok=True)
        with open(os.path.join(dest, "items", "sounds.json"), "w", encoding="utf-8", newline="\n") as f:
            f.write('{\n  "format": "tubekit.sounds",\n  "version": 1,\n  "replace": [\n  ]\n}\n')
    write_json(j, data)
    if getattr(a, "sounds", False):
        print(f"New sound mod {name} in {dest}. Put your sound files in items\\sounds, write items\\sounds.json, "
              "then run build.cmd there.")
    else:
        print(f"New mod {name} in {dest}. Check tubekit.json, then run build.cmd there.")
    return 0


def cmd_unity_new(a):
    from tk import unitynew
    unitynew.make(a.folder, name=a.name, package=a.package, embed=a.embed)
    return 0


def cmd_unity_update(a):
    from tk import unitynew
    return unitynew.update(a.project, package=a.package, yes=a.yes)


def cmd_unity_use(a):
    from tk import unitynew
    unitynew.use(a.project, package=a.package, old=a.old)
    return 0


def project_and_retubed(a):
    p = Project.load(a.project)
    return p, rt.find(a.retubed, p.data)


def cmd_build(a):
    p, r = project_and_retubed(a)
    dll = modbuild.build(p, r, release=a.release, tubekit=a.tubekit)
    if a.install:
        modbuild.install(p, r, dll)
    return 0


def cmd_install(a):
    p, r = project_and_retubed(a)
    dll = p.dll(a.release)
    if not os.path.isfile(dll):
        raise ToolError(f"No build at {dll}. Run build first.", 2)
    modbuild.install(p, r, dll)
    return 0


def cmd_generate(a):
    p = Project.load(a.project)
    p.check()
    for f in modbuild.generate(p):
        print(f)
    return 0


def cmd_package(a):
    p, r = project_and_retubed(a)
    pkg.package(p, r, out_dir=a.out, build=not a.no_build, tubekit=a.tubekit)
    return 0


def cmd_release_check(a):
    p, r = project_and_retubed(a)
    return release_check(p, r)


def cmd_test(a):
    mods = list(a.mod or [])
    p = None
    if not mods or a.project:
        try:
            p = Project.load(a.project)
        except ToolError:
            if not mods:
                raise
    r = rt.find(a.retubed, p.data if p else None)
    without = getattr(a, "without_tubekit", False)
    if without and (not a.mod or a.project):
        raise ToolError("--without-tubekit runs built mods only: give them with --mod, and no --project.", 2)
    # one TubeKit for the build and the run, found in one order (tk.retubed.tubekit_dll)
    tubekit = None if without else rt.tubekit_dll(r, a.tubekit)
    if p is not None and not mods:
        dll = modbuild.build(p, r, release=False, tubekit=tubekit)
        # only the developer build's own files go to the test: the DLL, bundles, and item package, never build\release
        staged = os.path.join(p.root, "obj", "test_mod", p.assembly)
        rmtree(os.path.dirname(staged))
        mods = [modbuild.payload(p, dll, staged)]
    request = a.suite or a.test
    if request and ":" in request:
        pass
    else:
        if not request:
            suites = p.suites() if p else []
            if len(suites) != 1:
                raise ToolError("Give the suite with --suite <name>" + (f" (this mod has {', '.join(suites)})." if suites else "."), 2)
            request = suites[0]
        if not SUITE_RX.match(request):
            raise ToolError(f"{request}: a suite's name is letters, digits, hyphens, and underscores.", 2)
        guid = p.guid if p and not a.mod else runner.guid_of(mods[0], r)
        request = f"{guid}:{request}"
    out = a.out or os.path.join(p.root if p else os.getcwd(), "selftest_out",
                                request.replace(":", ".").replace("\\", "_").replace("/", "_"))
    opts = runner.Options(retubed=r, mods=mods + list(a.also or []), tubekit=tubekit, request=request,
                          timeout=a.timeout, out=out, window=a.window, sound=a.sound, opening=a.opening, keep=a.keep,
                          saves=a.saves, config=a.config or [], game_args=a.game_arg or [], fake_game=a.fake_game,
                          without_tubekit=without)
    code, _ = runner.run(opts)
    return code


CONVERTER = ("convert", "inspect", "find-h3vr", "verify")
# runs tubekit_py from TubeKit's own python folder in isolated mode (-I): no PYTHONPATH, no user site, and neither the
# current folder nor a mod's folder on the path, so nothing in a mod being converted can stand in for a module
BOOT = "import runpy, sys; sys.path.insert(0, sys.argv.pop(1)); runpy.run_module('tubekit_py', run_name='__main__')"
# the campaign file's checker and seed baker, run the same way
CAMPAIGNS_BOOT = "import runpy, sys; sys.path.insert(0, sys.argv.pop(1)); runpy.run_module('tubekit_py.campaignpkg', run_name='__main__')"
# the sound replacement file's checker, run the same way
SOUNDS_BOOT = "import runpy, sys; sys.path.insert(0, sys.argv.pop(1)); runpy.run_module('tubekit_py.soundpkg', run_name='__main__')"


def converter_dir():
    """TubeKit's python folder: beside these tools (TubeKit's plugin folder, or the repository)"""
    py_dir = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "python")
    if not os.path.isfile(os.path.join(py_dir, "tubekit_py", "__main__.py")):
        raise ToolError(f"TubeKit's converter is not at {py_dir}.", 2)
    return py_dir


def cmd_convert(a, rest):
    """tubekit.py convert | inspect | find-h3vr | verify: python -m tubekit_py with TubeKit's converter"""
    import subprocess
    return subprocess.call([sys.executable, "-I", "-c", BOOT, converter_dir()] + list(rest))


def kit_dll(a, r, release):
    """--tubekit, else a fresh build of TubeKit from the repository"""
    if a.tubekit:
        return os.path.abspath(a.tubekit)
    import tempfile
    out = tempfile.mkdtemp(prefix="tubekit_build_")
    return kittests.build_tubekit(r, out, release=release)


def cmd_kit_install(a):
    from tk import kitpack
    r = rt.find(a.retubed)
    r.check_build_tools()
    kitpack.install(kit_dll(a, r, release=False), r)
    return 0


def cmd_kit_package(a):
    from tk import kitpack
    r = rt.find(a.retubed)
    r.check_build_tools()
    kitpack.package(kit_dll(a, r, release=True), os.path.abspath(a.out or os.path.join(kittests.REPO, "dist")))
    return 0


def cmd_content(a):
    from tk import content as C
    r = rt.find(a.retubed)
    out = os.path.abspath(a.out or C.default_out(r))
    tubekit = None if a.fake_game and not a.tubekit else rt.tubekit_dll(r, a.tubekit)
    opts = runner.Options(retubed=r, mods=[], tubekit=tubekit, listing=True, installed=not a.no_mods, prefabs=not a.no_prefabs,
                          timeout=a.timeout, out=out, window=a.window, sound=a.sounds, keep=a.keep, fake_game=a.fake_game)
    code, s = runner.run(opts)
    if code == 0:
        data = C.read(os.path.join(out, C.FILE))
        if isinstance(data.get("prefabsRead"), int):
            print(f"{data['prefabsRead']} prefabs read in {data.get('prefabSeconds')} s.")
        pages = C.write_pages(data, out)
        print(f"{len(pages)} pages in {out}. Start with {pages[0]}. They describe your own game: keep them on your PC.")
        n = len(C.problems(data))
        if n:
            print(f"{n} problem{'' if n == 1 else 's'} in the listing: see the end of {pages[0]}.")
        if a.sounds and "sounds" not in (data.get("kinds") or {}):
            print(f"No sounds were listed: the TubeKit that ran ({data.get('tubekit') or 'unknown version'}) does not list "
                  "sounds. It needs TubeKit 1.0.0 or newer. Install it, or give --tubekit <TubeKit.dll>.")
            return 1
    return code


def cmd_templates(a):
    from tk import templates as T
    r = rt.find(a.retubed)
    ids = T.parse_ids(a.ids)
    if a.for_package:
        ids += [i for i in T.ids_from_package(os.path.abspath(a.for_package)) if i not in ids]
    if not ids:
        raise ToolError("Give the templates with --ids <ID>,<ID>, or a package with --for <package folder>.", 2)
    out = os.path.abspath(a.out or T.default_out(r))
    tubekit = None if a.fake_game and not a.tubekit else rt.tubekit_dll(r, a.tubekit)
    items = item_options(a, r, ids)
    opts = runner.Options(retubed=r, mods=[], tubekit=tubekit, sheets=ids, items=items, installed=False, timeout=a.timeout, out=out,
                          window=a.window, sound=False, keep=a.keep, fake_game=a.fake_game)
    code, _ = runner.run(opts)
    if code != 0:
        return code
    data = T.read_run(os.path.join(out, T.RUN_FILE))
    pages, bad = T.write_pages(data, out)
    for p in data["problems"] + bad:
        print("No sheet: " + p)
    if pages:
        print(f"{len(pages)} sheet{'' if len(pages) == 1 else 's'} in {out}: " + ", ".join(os.path.basename(p) for p in pages) +
              ". They describe your own game: keep them on your PC.")
    item_ok = item_report(items)
    return 0 if pages and not data["problems"] and not bad and item_ok else 1


def item_options(a, r, ids):
    """--item-sheets: the runner's item sheet options for these IDs, else None"""
    if not getattr(a, "item_sheets", False) or not ids:
        return None
    from tk import itemsheet as IS
    return {"ids": list(ids), "out": os.path.abspath(a.items_out or IS.default_out(r)), "noTextures": bool(getattr(a, "no_textures", False))}


def item_report(items):
    """the item sheets' pages and problems after a run that wrote them -> True when nothing had a problem"""
    if items is None:
        return True
    from tk import itemsheet as IS
    out = items["out"]
    run = IS.read_run(os.path.join(out, IS.RUN_FILE))
    pages, bad = IS.write_pages(run, out)
    for p in run["problems"] + bad:
        print("Problem: " + p)
    n = len(pages)
    print(f"{n} item sheet{'' if n == 1 else 's'} in {out}. They describe your own game: keep them on your PC.")
    return not run["problems"] and not bad


def cmd_hands(a):
    from tk import hands as HK
    r = rt.find(a.retubed)
    items = HK.parse_ids(a.items, "--items")
    if a.for_package:
        items += [i for i in HK.ids_from_package(os.path.abspath(a.for_package)) if i not in items]
    gloves = HK.parse_gloves(a.gloves)
    out = os.path.abspath(a.out or HK.default_out(r))
    tubekit = None if a.fake_game and not a.tubekit else rt.tubekit_dll(r, a.tubekit)
    item_sheets = item_options(a, r, items)
    opts = runner.Options(retubed=r, mods=[], tubekit=tubekit, hands={"gloves": gloves, "items": items, "noTextures": a.no_textures},
                          items=item_sheets, installed=False,
                          timeout=a.timeout, out=out, window=a.window, sound=False, keep=a.keep, fake_game=a.fake_game)
    code, _ = runner.run(opts)
    if code != 0:
        return code
    sheet = HK.read_run(os.path.join(out, HK.RUN_FILE))
    pages, bad = HK.write_pages(sheet, out)
    for p in sheet["problems"] + bad:
        print("Problem: " + p)
    m, i = len(sheet["models"]), len(sheet["items"])
    print(f"{m} hand model{'' if m == 1 else 's'} and {i} item{'' if i == 1 else 's'} in {out}. Start with {pages[0]}. "
          "They describe your own game: keep them on your PC.")
    item_ok = item_report(item_sheets)
    return 0 if not sheet["problems"] and not bad and item_ok else 1


def cmd_items(a):
    from tk import itemsheet as IS
    r = rt.find(a.retubed)
    ids = IS.parse_ids(a.ids)
    if a.for_package:
        ids += [i for i in IS.ids_from_package(os.path.abspath(a.for_package)) if i not in ids]
    if not ids:
        raise ToolError("Give the game items with --ids <ID>,<ID>, or a package with --for <package folder>.", 2)
    out = os.path.abspath(a.out or IS.default_out(r))
    tubekit = None if a.fake_game and not a.tubekit else rt.tubekit_dll(r, a.tubekit)
    items = {"ids": ids, "out": out, "noTextures": a.no_textures}
    opts = runner.Options(retubed=r, mods=[], tubekit=tubekit, items=items, installed=False, timeout=a.timeout, out=out,
                          window=a.window, sound=False, keep=a.keep, fake_game=a.fake_game)
    code, _ = runner.run(opts)
    if code != 0:
        return code
    return 0 if item_report(items) else 1


def item_sheet_options(sp):
    """--item-sheets and --items-out, on the commands that read game items"""
    sp.add_argument("--item-sheets", action="store_true", help="also write the item sheet of each item read, in the same "
                    "start of the game")
    sp.add_argument("--items-out", help="the item sheets' folder (default: UserSettings\\TubeKit\\items in a Unity "
                    "project, else TubeKit\\items\\<RETUBED version>_<game build> in your user folder)")


def cmd_test_kit(a):
    r = rt.find(a.retubed)
    r.check_build_tools()
    only = {x.strip().lower() for x in (a.only or "").split(",") if x.strip()} or None
    out = os.path.abspath(a.out or os.path.join(kittests.REPO, "tests", "_out", "selftest"))
    code, _ = kittests.run_all(r, out, tubekit=a.tubekit, only=only, timeout=a.timeout, window=a.window,
                               sound=a.sound, fake_game=a.fake_game)
    return code


def main(argv=None):
    argv = list(sys.argv[1:] if argv is None else argv)
    if argv and argv[0] == "sounds":
        import subprocess
        try:
            return subprocess.call([sys.executable, "-I", "-c", SOUNDS_BOOT, converter_dir()] + list(argv[1:]))
        except ToolError as e:
            print(str(e))
            return e.code
    if argv and argv[0] == "campaigns":
        import subprocess
        try:
            return subprocess.call([sys.executable, "-I", "-c", CAMPAIGNS_BOOT, converter_dir()] + list(argv[1:]))
        except ToolError as e:
            print(str(e))
            return e.code
    if argv and argv[0] in CONVERTER:
        try:
            return cmd_convert(None, argv)
        except ToolError as e:
            print(str(e))
            return e.code
    ap = argparse.ArgumentParser(prog="tubekit.py", description="TubeKit's tools for RETUBED mods.",
                                 formatter_class=argparse.RawDescriptionHelpFormatter, epilog=__doc__)
    sub = ap.add_subparsers(dest="command")

    def common(sp):
        sp.add_argument("--retubed", help="the RETUBED folder (default: tubekit.json's, then C:\\RETUBED)")
        sp.add_argument("--project", help="the mod's folder (default: this folder or above it)")
        sp.add_argument("--tubekit", help="the TubeKit.dll to build against and test with (default: the installed one)")

    sp = sub.add_parser("new", help="start a mod from TubeKit's template")
    sp.add_argument("folder")
    sp.add_argument("--name")
    sp.add_argument("--author")
    sp.add_argument("--guid")
    sp.add_argument("--retubed")
    sp.add_argument("--sounds", action="store_true",
                    help="a sound mod: an items folder with sounds.json and a sounds folder, shipped with the mod")
    sp.set_defaults(func=cmd_new)

    sp = sub.add_parser("unity-new", help="make a Unity project for TubeKit for Unity")
    sp.add_argument("folder")
    sp.add_argument("--name", help="the first mod's name, for TubeKit > Set Up Project")
    sp.add_argument("--package", help="TubeKit for Unity's folder (default: unity\\com.retubed.tubekit beside these tools)")
    sp.add_argument("--embed", action="store_true", help="copy the package into the project instead of naming its folder")
    sp.set_defaults(func=cmd_unity_new)

    sp = sub.add_parser("unity-update", help="find the copies of TubeKit for Unity in a Unity project and move it onto the one beside these tools")
    sp.add_argument("project")
    sp.add_argument("--package", help="TubeKit for Unity's folder (default: unity\\com.retubed.tubekit beside these tools)")
    sp.add_argument("--yes", action="store_true", help="no question: update at once")
    sp.set_defaults(func=cmd_unity_update)

    sp = sub.add_parser("unity-use", help="move a Unity project onto TubeKit for Unity beside these tools")
    sp.add_argument("project")
    sp.add_argument("--package", help="TubeKit for Unity's folder (default: unity\\com.retubed.tubekit beside these tools)")
    sp.add_argument("--old", action="append", help="the project's old copy of the package, under Assets or Packages: to the Recycle Bin (more than once for several)")
    sp.set_defaults(func=cmd_unity_use)

    sp = sub.add_parser("build", help="compile the mod")
    common(sp)
    sp.add_argument("--release", action="store_true", help="the players' build: defines RELEASE, leaves out SelfTest*.cs")
    sp.add_argument("--install", action="store_true", help="then copy it into RETUBED")
    sp.set_defaults(func=cmd_build)

    sp = sub.add_parser("install", help="copy the last build into RETUBED")
    common(sp)
    sp.add_argument("--release", action="store_true")
    sp.set_defaults(func=cmd_install)

    sp = sub.add_parser("generate", help="write obj\\ModInfo.cs and obj\\AssemblyInfo.cs")
    sp.add_argument("--project")
    sp.set_defaults(func=cmd_generate)

    sp = sub.add_parser("package", help="make the players' zip and check it")
    common(sp)
    sp.add_argument("--out", help="where the zip goes (default: dist)")
    sp.add_argument("--no-build", action="store_true", help="package the release build as it is")
    sp.set_defaults(func=cmd_package)

    sp = sub.add_parser("release-check", help="would players be offered your latest GitHub release (one request)")
    common(sp)
    sp.set_defaults(func=cmd_release_check)

    def test_opts(sp):
        sp.add_argument("--timeout", type=float, default=runner.DEFAULT_TIMEOUT, help="seconds before the game is stopped")
        sp.add_argument("--out", help="where the results, pictures, and logs go")
        sp.add_argument("--window", choices=("normal", "aside", "minimized"), default="aside",
                        help="aside (default): the game window goes to another monitor when there is one")
        sp.add_argument("--sound", action="store_true", help="with the game's sound (default: silent)")
        sp.add_argument("--fake-game", help=argparse.SUPPRESS)

    sp = sub.add_parser("test", help="run a self-test suite in the game")
    common(sp)
    sp.add_argument("--suite", help="the suite's name, or <mod GUID>:<suite>")
    sp.add_argument("--test", help="the same as --suite")
    sp.add_argument("--mod", action="append", help="a built mod to test: its folder, zip, or DLL")
    sp.add_argument("--also", action="append", help="another mod to load with it (repeat)")
    sp.add_argument("--keep", action="store_true", help="leave the game open after the run")
    sp.add_argument("--opening", action="store_true", help="go through the game's opening instead of straight to the Hub")
    sp.add_argument("--saves", help="a save folder to start from (copied; default: a new, empty one)")
    sp.add_argument("--config", action="append", help="a config file or folder for the mods (copied)")
    sp.add_argument("--game-arg", action="append", help="one more argument for the game (repeat)")
    sp.add_argument("--without-tubekit", action="store_true",
                    help="the game with the --mod mods only and without TubeKit (a check of saves the game alone reads)")
    test_opts(sp)
    sp.set_defaults(func=cmd_test)

    sp = sub.add_parser("kit-install", help="TubeKit's repository: install TubeKit into RETUBED")
    sp.add_argument("--retubed")
    sp.add_argument("--tubekit", help="this TubeKit.dll (default: build it from the repository)")
    sp.set_defaults(func=cmd_kit_install)

    sp = sub.add_parser("kit-package", help="TubeKit's repository: make TubeKit's players' zip")
    sp.add_argument("--retubed")
    sp.add_argument("--tubekit", help="this TubeKit.dll (default: build the release from the repository)")
    sp.add_argument("--out", help="where the zip goes (default: dist)")
    sp.set_defaults(func=cmd_kit_package)

    sp = sub.add_parser("content", help="list the game's content IDs (items, VendO folders, levels, mounts, ...)")
    sp.add_argument("--retubed")
    sp.add_argument("--tubekit", help="this TubeKit.dll (default: as build finds it)")
    sp.add_argument("--no-mods", action="store_true", help="the game alone, without your installed mods")
    sp.add_argument("--no-prefabs", action="store_true",
                    help="skip reading the prefabs that tell which items can be templates and each gun's class (faster)")
    sp.add_argument("--sounds", action="store_true", help="start the game with sound and list its sounds too")
    sp.add_argument("--keep", action="store_true", help="leave the game open after the listing")
    sp.add_argument("--timeout", type=float, default=900, help="seconds before the game is stopped")
    sp.add_argument("--out", help="default: TubeKit\\content\\<RETUBED version>_<game build> in your user folder")
    sp.add_argument("--window", choices=("normal", "aside", "minimized"), default="aside")
    sp.add_argument("--fake-game", help=argparse.SUPPRESS)
    sp.set_defaults(func=cmd_content)

    sp = sub.add_parser("templates", help="write a sheet of each template: its parts, points, and values")
    sp.add_argument("--retubed")
    sp.add_argument("--tubekit", help="this TubeKit.dll (default: as build finds it)")
    sp.add_argument("--ids", help="the templates' item IDs, such as G17Gen3,GPistol_9mm_17rd_Magazine")
    sp.add_argument("--for", dest="for_package", help="every template a package's items.json names (its folder)")
    sp.add_argument("--keep", action="store_true", help="leave the game open after the sheets")
    sp.add_argument("--timeout", type=float, default=900, help="seconds before the game is stopped")
    sp.add_argument("--out", help="default: UserSettings\\TubeKit\\templates in a Unity project, else "
                    "TubeKit\\templates\\<RETUBED version>_<game build> in your user folder")
    sp.add_argument("--window", choices=("normal", "aside", "minimized"), default="aside")
    sp.add_argument("--fake-game", help=argparse.SUPPRESS)
    item_sheet_options(sp)
    sp.set_defaults(func=cmd_templates)

    sp = sub.add_parser("hands", help="write the hand sheet: the hand's joints and models, and items' hand shapes")
    sp.add_argument("--retubed")
    sp.add_argument("--tubekit", help="this TubeKit.dll (default: as build finds it)")
    sp.add_argument("--gloves", help="glove items to read too, such as Gloves_Camo_1,Gloves_Furry_1, or all (default: the "
                    "bare hand and the gloves worn)")
    sp.add_argument("--items", help="game items whose grab points and hand shapes to read, such as G17Gen3,Laser_Nstar")
    sp.add_argument("--for", dest="for_package", help="every game item a package's items.json copies a hold from or "
                    "names as a template (its folder)")
    sp.add_argument("--no-textures", action="store_true", help="leave out the maps (faster)")
    sp.add_argument("--keep", action="store_true", help="leave the game open after the sheet")
    sp.add_argument("--timeout", type=float, default=900, help="seconds before the game is stopped")
    sp.add_argument("--out", help="default: UserSettings\\TubeKit\\hands in a Unity project, else "
                    "TubeKit\\hands\\<RETUBED version>_<game build> in your user folder")
    sp.add_argument("--window", choices=("normal", "aside", "minimized"), default="aside")
    sp.add_argument("--fake-game", help=argparse.SUPPRESS)
    item_sheet_options(sp)
    sp.set_defaults(func=cmd_hands)

    sp = sub.add_parser("items", help="write the item sheet of game items: their meshes, materials, and base maps")
    sp.add_argument("--retubed")
    sp.add_argument("--tubekit", help="this TubeKit.dll (default: as build finds it)")
    sp.add_argument("--ids", help="the game items' IDs, such as G17Gen3,M4A1")
    sp.add_argument("--for", dest="for_package", help="every game item a package's items.json names: the items of its "
                    "skins and game parts, and its templates (its folder)")
    sp.add_argument("--no-textures", action="store_true", help="leave out the base maps (faster)")
    sp.add_argument("--keep", action="store_true", help="leave the game open after the sheets")
    sp.add_argument("--timeout", type=float, default=900, help="seconds before the game is stopped")
    sp.add_argument("--out", help="default: UserSettings\\TubeKit\\items in a Unity project, else "
                    "TubeKit\\items\\<RETUBED version>_<game build> in your user folder")
    sp.add_argument("--window", choices=("normal", "aside", "minimized"), default="aside")
    sp.add_argument("--fake-game", help=argparse.SUPPRESS)
    sp.set_defaults(func=cmd_items)

    for name in CONVERTER:
        sub.add_parser(name, help="TubeKit's converter: python -m tubekit_py " + name + " (see its --help)", add_help=False)
    sub.add_parser("sounds", help="check a sounds.json (see its --help)", add_help=False)
    sub.add_parser("campaigns", help="check a campaigns.json, or bake a campaign seed into its stages (see its --help)", add_help=False)

    sp = sub.add_parser("test-kit", help="TubeKit's own module tests, one table")
    sp.add_argument("--retubed")
    sp.add_argument("--tubekit", help="test this TubeKit.dll (default: build TubeKit from the repository)")
    sp.add_argument("--only", help="modules, such as settings,vendo")
    test_opts(sp)
    sp.set_defaults(func=cmd_test_kit)

    a = ap.parse_args(argv)
    if not getattr(a, "func", None):
        ap.print_help()
        return 2
    try:
        return a.func(a)
    except ToolError as e:
        print(str(e))
        return e.code
    except KeyboardInterrupt:
        print("stopped")
        return 1


if __name__ == "__main__":
    sys.exit(main())
