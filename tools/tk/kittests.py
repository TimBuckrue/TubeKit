"""TubeKit's own module tests in the game: every tests\\<module>\\mod folder of the TubeKit repository is a small test
mod. Each is built against a fresh TubeKit.dll, then each of its suites runs in its own start of the game, with only
TubeKit and that mod staged. One table at the end.

A test mod folder holds either a tubekit.json (a project, as the template's) or only .cs files (a loose mod: every .cs
file under it is compiled, the DLL is named after the module, and every other file ships beside the DLL). Its suites
are tubekit.json's "suites", else every mod.SelfTest.Suite("name", ...) call in its sources. Suites a tubekit.json lists
in "pairSuites" run only as steps of tests\\saves\\run_pair.py (with its config, on the save folder of the step before):
test-kit leaves them out and says so in one line. A tubekit.json's "companions" are other test mod folders, built against
the same TubeKit and staged beside the mod for each of its suites (tests\\wristmenu\\neighbor, a mod that adds wrist
menu entries without TubeKit), its "suiteArgs" add game arguments to one suite's start, and its "suiteConfig" stages
config files or folders into the BepInEx\\config of one suite's start (tests\\sounds\\mod turns TubeKit's sound names
switch on that way). A test mod's config folder is staged only when "suiteConfig" names it. Suites in "suiteSound" start
with the game's sound on even without --sound (tests\\sounds\\mod needs the sound banks).
"""
import glob
import os
import shutil
import time

from . import modbuild, runner
from . import results as R
from .common import ToolError, plain_name, read_json, rmtree
from .project import Project

TOOLS = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LEFT_RUNNING_WAIT = 120          # seconds a game that would not end gets to close by itself before the run stops
REPO = os.path.dirname(TOOLS)


def discover(repo=REPO, only=None):
    """[(module, mod folder)] in name order"""
    out = []
    for d in sorted(glob.glob(os.path.join(repo, "tests", "*", "mod"))):
        module = os.path.basename(os.path.dirname(d))
        if only and module.lower() not in only:
            continue
        if os.path.isdir(d):
            out.append((module, d))
    return out


def build_tubekit(r, out, say=print, release=False):
    """TubeKit's own build (tools\\build.py's compile) into out -> the DLL"""
    import importlib.util
    spec = importlib.util.spec_from_file_location("_tubekit_build", os.path.join(TOOLS, "build.py"))
    b = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(b)
    dll = os.path.join(out, "TubeKit.dll")
    ok, errs, warns, text = b.compile_dll(b.references(r.game, r.bepinex), b.sources(), dll, b.find_csc(r.roslyn), r.dotnet,
                                          defines=["RELEASE"] if release else [])
    if not ok:
        raise ToolError("TubeKit does not compile:\n" + ("\n".join(errs[:30]) or text), 1)
    say(f"TubeKit built: {dll} ({len(warns)} warnings)")
    return dll


def run_all(r, out, tubekit=None, only=None, timeout=None, window="aside", sound=False, say=print, fake_game=None,
            repo=REPO):
    """-> (exit status, rows)"""
    os.makedirs(out, exist_ok=True)
    mods = discover(repo, only)
    if not mods:
        raise ToolError("No module test mods found (tests\\<module>\\mod).", 2)
    tk = tubekit or build_tubekit(r, os.path.join(out, "_tubekit"), say)
    rows = []
    left_out = []
    return_now = not_finished = False
    for module, folder in mods:
        if return_now:
            break
        p = Project.at(folder)
        if p.loose:
            p.data["assembly"] = "TubeKitTest" + plain_name(module)
        build_out = os.path.join(out, "_mods", module)
        rmtree(build_out)
        try:
            dll = modbuild.build(p, r, release=False, tubekit=tk, out_dir=build_out, say=lambda s: None)
        except ToolError as e:
            rows.append(dict(module=module, suite="-", passed=False, ok=0, bad=0, seconds=0,
                             reason="the test mod does not build: " + str(e).splitlines()[-1]))
            say(str(e))
            continue
        if p.loose:
            for f in p.loose_files():
                rel = os.path.relpath(f, p.root)
                os.makedirs(os.path.dirname(os.path.join(build_out, rel)), exist_ok=True)
                shutil.copy2(f, os.path.join(build_out, rel))
        else:
            for b in p.bundles:
                shutil.copy2(p.path(b), build_out)
            if p.items:   # the item package folder beside the DLL (tests\templates\mod)
                shutil.copytree(p.path(p.items), os.path.join(build_out, os.path.basename(p.items.rstrip("\\/"))))
        try:
            companions = build_companions(p, r, tk, out, module)
        except ToolError as e:
            rows.append(dict(module=module, suite="-", passed=False, ok=0, bad=0, seconds=0,
                             reason="a companion test mod does not build: " + str(e).splitlines()[-1]))
            say(str(e))
            continue
        try:
            guid = p.guid or runner.guid_of(dll, r)
        except ToolError as e:
            rows.append(dict(module=module, suite="-", passed=False, ok=0, bad=0, seconds=0, reason=str(e)))
            continue
        expect = expectations(folder)
        suites, pair = split_suites(p.suites(), expect, p.pair_suites())
        left_out += pair
        if not suites and pair:
            continue
        if not suites:
            rows.append(dict(module=module, suite="-", passed=False, ok=0, bad=0, seconds=0,
                             reason="no suite found (mod.SelfTest.Suite(\"name\", ...) in its sources)"))
            continue
        for suite in suites:
            opts = runner.Options(retubed=r, mods=[build_out] + companions, tubekit=tk, request=f"{guid}:{suite}",
                                  game_args=p.suite_args(suite), config=p.suite_config(suite),
                                  out=os.path.join(out, f"{module}.{suite}"), window=window,
                                  sound=sound or p.suite_sound(suite),
                                  timeout=timeout or runner.DEFAULT_TIMEOUT, quiet=True, fake_game=fake_game)
            t0 = time.time()
            try:
                code, s = runner.run(opts, say=say)
                ok, reason = s["passed"], s["reason"]
                if suite in expect and os.path.isfile(s["results"]):
                    ok, reason = as_expected(s["results"], expect[suite])
                rows.append(dict(module=module, suite=suite, passed=ok, ok=s.get("checks_passed", 0),
                                 bad=s.get("checks_failed", 0), seconds=round(time.time() - t0), reason=reason))
                if s.get("left_running"):
                    # a game that is slow to go: give it two more minutes before the rest is given up
                    end = time.time() + LEFT_RUNNING_WAIT
                    while r.game_running() and time.time() < end:
                        time.sleep(1.0)
                    if r.game_running():
                        say("The game of the last suite is still running: the remaining suites are not started.")
                        return_now = not_finished = True
                        break
                    say("The game of the last suite has closed: going on.")
            except ToolError as e:
                rows.append(dict(module=module, suite=suite, passed=False, ok=0, bad=0, seconds=0, reason=str(e)))
                if e.code == 2 and "running" in str(e):
                    return_now = not_finished = True
                    break
    say("")
    say(table(rows))
    if left_out:
        say(pair_line(left_out))
    bad = [x for x in rows if not x["passed"]]
    if not_finished:
        # never "ALL PASS" for a run that stopped early: the suites after the stop did not run at all
        say(f"NOT FINISHED: the run stopped after {len(rows)} suites, the suites after that did not run"
            + (f" ({len(bad)} of those that ran failed)" if bad else "") + ". Run it again.")
        return 1, rows
    say("ALL PASS" if not bad else f"FAILED: {len(bad)} of {len(rows)} suites")
    return (0 if not bad else 1), rows


def build_companions(p, r, tk, out, module):
    """the test mods a tubekit.json names in "companions", each built against TubeKit into its own folder -> the folders"""
    folders = []
    for i, folder in enumerate(p.companions()):
        c = Project.at(folder)
        if c.loose:
            c.data["assembly"] = "TubeKitTest" + plain_name(module) + "Companion" + str(i + 1)
        dest = os.path.join(out, "_mods", module + "_" + c.assembly)
        rmtree(dest)
        modbuild.build(c, r, release=False, tubekit=tk, out_dir=dest, say=lambda s: None)
        if c.loose:
            for f in c.loose_files():
                rel = os.path.relpath(f, c.root)
                os.makedirs(os.path.dirname(os.path.join(dest, rel)), exist_ok=True)
                shutil.copy2(f, os.path.join(dest, rel))
        else:
            for b in c.bundles:
                shutil.copy2(c.path(b), dest)
        folders.append(dest)
    return folders


def split_suites(listed, expect, pair):
    """(the suites test-kit runs, the pair-only ones it leaves out): the listed suites and those only expect.json names,
    in that order, without the pair-only ones"""
    all_ = list(listed) + [x for x in expect if x not in listed]
    return [x for x in all_ if x not in pair], [x for x in all_ if x in pair]


def pair_line(left_out):
    """the one line about the suites left out"""
    return ("Left out, they run only in tests\\saves\\run_pair.py: " + ", ".join(sorted(set(left_out))) +
            ". See the command in that file's help.")


def expectations(folder):
    """expect.json beside a test mod's sources: {suite: {"exit", "end", "passed", "failed", "failed_checks"}} for
    suites that must end in a given way (a failing check on purpose, a stage over its limit, nothing ran). A suite
    named there runs even when no source adds it"""
    p = os.path.join(folder, "expect.json")
    if not os.path.isfile(p):
        return {}
    try:
        data = read_json(p)
    except ValueError as e:
        raise ToolError(f"{p} is not valid JSON: {e}", 2)
    return {k: v for k, v in data.items() if isinstance(v, dict)}


def as_expected(path, want):
    """(the results match the expectation, why not)"""
    try:
        res = R.read(path)
    except R.ResultsError as e:
        return False, str(e)
    if not res.complete:
        return False, "the run did not end"
    got = {"exit": res["exit"], "end": res["end"], "passed": sum(1 for c in res.checks if c.get("ok")),
           "failed": len(res.failed_checks), "failed_checks": [c.get("what") for c in res.failed_checks]}
    diff = [f"{k} {got[k]!r}, expected {v!r}" for k, v in want.items() if k in got and got[k] != v]
    if diff:
        return False, "not as expected: " + "; ".join(diff)
    return True, "as expected"


def table(rows):
    head = ("module", "suite", "result", "passed", "failed", "seconds", "why")
    data = [(r["module"], r["suite"], "PASS" if r["passed"] else "FAIL", str(r["ok"]), str(r["bad"]),
             str(r["seconds"]), "" if r["passed"] else r["reason"]) for r in rows]
    widths = [max(len(head[i]), *(len(d[i]) for d in data)) if data else len(head[i]) for i in range(6)]
    fmt = lambda t: "  ".join(t[i].ljust(widths[i]) for i in range(6)) + "  " + t[6]  # noqa: E731
    return "\n".join([fmt(head), fmt(tuple("-" * w for w in widths) + ("---",))] + [fmt(d) for d in data])
