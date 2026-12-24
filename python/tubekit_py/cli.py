"""The command line. Run it with RETUBED's Python (or any Python 3.12 with the same packages), from the folder that
holds tubekit_py:

    python -m tubekit_py inspect <mod folder, zip, .deli, or Unity files> [--prefab NAME] [--object ID] [--json]
    python -m tubekit_py find-h3vr [--h3vr <folder>] [--no-steam]
    python -m tubekit_py convert <recipe.json> --out <folder> [--sheets <folder>] [--content <folder>]
                                 [--choices <file>] [--h3vr <folder>] [--no-steam] [--progress]
                                 [--tag @@TK] [--parent-pid N] [--no-lock] [--force]
    python -m tubekit_py verify <folder>

convert writes an item package into --out: items.json, meshes.bin, tex\\, sfx\\, the origin marker
(tubekit.origin.json, which says whether the folder may be shipped), HANDWORK.md, report.json, convert_log.txt, and
manifest.json last. With --progress it also prints the lines TubeKit's Tasks module reads.

Exit codes: 0 done, 1 a wrong command line or recipe, 2 a source (or H3VR) not found, 3 the conversion failed,
4 the result did not pass its check, 5 the game ended, 6 the output folder cannot be used, 7 another program is
writing it, 8 not enough free disk space.
"""
import argparse
import json
import os
import sys
import time
import traceback

from . import PRODUCER, h3vr
from . import progress as PG

STAGES = (
    ("recipe ", "reading the recipe", 1),
    ("source ", "opening the files", 2),
    ("item ", "converting the items", 10),
    ("textures and meshes", "writing textures and meshes", 6),
    ("verifying", "checking the result", 2),
)
NEED_FREE = 256 << 20


class _Args(argparse.ArgumentParser):
    def error(self, message):
        self.print_usage(sys.stderr)
        print(f"{self.prog}: {message}", file=sys.stderr)
        sys.exit(PG.EXIT_BAD_ARGS)


def parser():
    ap = _Args(prog="python -m tubekit_py", description="TubeKit's converter for content of the first game, H3VR.")
    sub = ap.add_subparsers(dest="cmd", required=True)
    p = sub.add_parser("inspect", help="what a mod or Unity files hold")
    p.add_argument("paths", nargs="+")
    p.add_argument("--prefab")
    p.add_argument("--object", type=int)
    p.add_argument("--json", action="store_true")
    p = sub.add_parser("find-h3vr", help="where H3VR is, and its build")
    p.add_argument("--h3vr")
    p.add_argument("--no-steam", action="store_true")
    p.add_argument("--json", action="store_true")
    p = sub.add_parser("convert", help="run a conversion recipe")
    p.add_argument("recipe")
    p.add_argument("--out", required=True)
    p.add_argument("--choices", help="a choices file anywhere, used in place of the recipe's \"choices\"")
    p.add_argument("--content", help="your content listing (tubekit.py content): its folder or content.json. The guns, "
                   "magazines, and rounds templates are chosen from come from it")
    p.add_argument("--sheets", help="a folder of template sheets (tubekit.py templates): rounds, magazines, and guns are lined up by them")
    p.add_argument("--h3vr")
    p.add_argument("--no-steam", action="store_true")
    p.add_argument("--progress", action="store_true")
    p.add_argument("--tag", default=PG.DEFAULT_TAG)
    p.add_argument("--parent-pid", type=int, default=0)
    p.add_argument("--no-lock", action="store_true")
    p.add_argument("--force", action="store_true")
    p.add_argument("--quiet", action="store_true", help="the log goes to convert_log.txt only")
    p = sub.add_parser("verify", help="check an item package or a converted folder")
    p.add_argument("folder")
    p.add_argument("--quick", action="store_true", help="sizes only, no hashes")
    return ap


def main(argv=None):
    a = parser().parse_args(argv)
    if a.cmd == "inspect":
        return cmd_inspect(a)
    if a.cmd == "find-h3vr":
        return cmd_find(a)
    if a.cmd == "convert":
        return cmd_convert(a)
    return cmd_verify(a)


def cmd_inspect(a):
    from .inspect_files import inspect
    try:
        lines, data = inspect(a.paths, a.prefab, a.object)
    except Exception as e:
        print(f"Cannot inspect it: {e}")
        return PG.EXIT_FAILED
    if a.json:
        print(json.dumps(data, indent=1, default=str))
    else:
        print("\n".join(lines))
    return PG.EXIT_OK


def cmd_find(a):
    lines = []
    inst, how = h3vr.find_h3vr(a.h3vr, log=lines.append, use_steam=not a.no_steam)
    if not a.json:
        for ln in lines:
            print(ln)
    if not inst:
        msg = h3vr.not_found_message(how)
        print(json.dumps({"found": False, "reason": msg}) if a.json else msg)
        return PG.EXIT_SOURCE_NOT_FOUND
    d = h3vr.describe(inst)
    if a.json:
        print(json.dumps(dict(found=True, folder=inst, how=how, **d)))
    else:
        print(f"H3VR: {inst} (found in {how}). Steam build {d['steam_build'] or 'unknown'}, Unity {d['unity'] or 'unknown'}.")
    return PG.EXIT_OK


def cmd_verify(a):
    from .cache import verify
    from . import origin
    if not os.path.isdir(a.folder):
        print(f"{a.folder} is not a folder.")
        return PG.EXIT_BAD_ARGS
    # the converter always writes a manifest. A package made by hand or in Unity has none and is checked without one
    problems = verify(a.folder, deep=not a.quick, need_manifest=False)
    ok, why = origin.may_ship(a.folder)
    print(("May be shipped. " if ok else "Do not ship it. ") + why)
    if problems:
        print(f"{len(problems)} problem(s).")
        return PG.EXIT_NOT_VERIFIED
    print("The folder passed its check.")
    return PG.EXIT_OK


def cmd_convert(a):
    from . import recipe as R
    pg = PG.Progress(STAGES, on=a.progress, tag=a.tag)
    out = os.path.abspath(a.out)
    try:
        rc = R.load(a.recipe)
    except R.RecipeError as e:
        print(str(e))
        pg.fail(str(e).splitlines()[0])
        return PG.EXIT_BAD_ARGS
    for s in rc.sources.values():
        for p in s.paths if s.kind != "h3vr" else ():
            if os.path.normcase(os.path.abspath(out)).startswith(os.path.normcase(os.path.abspath(p)) + os.sep) \
                    or os.path.normcase(os.path.abspath(out)) == os.path.normcase(os.path.abspath(p)):
                pg.fail("the output folder is inside a source")
                print(f"{out} is inside the source {s.id}. Choose another --out.")
                return PG.EXIT_BAD_OUT
    lock = None
    if not a.no_lock:
        lock = PG.take_lock(out)
        if lock is None:
            print(f"{out} is being written by another program (it holds {PG.lock_path(out)}). Close it first.")
            pg.fail("another program is writing the output folder")
            return PG.EXIT_LOCKED
    from .convert import Converter, SourceNotFound, prepare_out
    try:
        why = prepare_out(out, a.force)
        if why:
            print(why)
            pg.fail("the output folder cannot be used")
            return PG.EXIT_BAD_OUT
        free = PG.free_space(out)
        if free < NEED_FREE:
            msg = f"there is not enough free disk space ({free >> 20} MB free on the drive of {out}, {NEED_FREE >> 20} MB needed)"
            print(msg)
            pg.fail(msg)
            return PG.EXIT_NO_SPACE
        log = PG.RunLog(os.path.join(out, "convert_log.txt"), pg, echo=not a.quiet)
        try:
            log(f"{PRODUCER}, Python {sys.version.split()[0]}")
            log(f"recipe {rc.name} ({os.path.basename(a.recipe)})")
            if a.parent_pid:
                PG.watch_parent(a.parent_pid, log)
            t0 = time.time()
            if a.sheets and not os.path.isdir(a.sheets):
                log(f"{a.sheets} is not a folder. The conversion goes on without sheets")
            conv = Converter(rc, out, log, h3vr_override=a.h3vr, use_steam=not a.no_steam,
                             sheets=os.path.abspath(a.sheets) if a.sheets and os.path.isdir(a.sheets) else None,
                             choices=a.choices, content=a.content)
            try:
                doc = conv.run()
            except SourceNotFound as e:
                log(str(e))
                pg.fail(str(e))
                return PG.EXIT_SOURCE_NOT_FOUND
            except Exception as e:
                log("the conversion failed:\n" + traceback.format_exc())
                pg.fail(f"an error stopped it ({e.__class__.__name__}: {e})")
                return PG.EXIT_FAILED
            rep = conv.report
            log(f"{len(doc['items'])} item(s), {len(doc['materials'])} materials, {len(doc['meshes'])} meshes, "
                f"{len(doc['sounds'])} sounds, {rep['counts']['textures']} textures"
                + (f", {rep['counts']['soundReplacements']} sound replacements of {rep['counts']['replacementClips']} "
                   "clips in sounds.json" if rep["counts"].get("soundReplacements") else ""))
            if rep["skipped"]:
                log(f"{len(rep['skipped'])} not converted: " + ", ".join(rep["skipped"]))
            log("verifying")
            from .cache import verify
            problems = verify(out, deep=True, log=log)
            if problems:
                log(f"the check found {len(problems)} problem(s), listed above")
                pg.fail(f"the converted files did not pass their check ({len(problems)} problem(s))")
                return PG.EXIT_NOT_VERIFIED
            ship = "It may be shipped: every source is marked as the author's own." if rep["shippable"] else \
                "Do not ship it: " + rep["shippableReason"]
            log(ship)
            pg.say(ship)
            log(f"done in {time.time() - t0:.0f} s: {out}")
            pg.done()
            return PG.EXIT_OK
        finally:
            log.close()
    finally:
        if lock:
            lock.release()
