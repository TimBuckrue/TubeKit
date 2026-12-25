"""A suite with TubeKit, then the same save folder in the game without TubeKit: one command.

    python tests\\saves\\run_pair.py --retubed <RETUBED folder> --project <mod folder> --suite <suite>
                                    [--tubekit <TubeKit.dll>] [--also <mod> ...] [--config <file or folder> ...]
                                    [--restart-suite <suite> [--restart-keeps-config]] [--skip-without]
                                    [--missing-project <mod folder> --missing-suite <suite>]
                                    [--out <folder>]

1. tubekit.py test --project <mod> --suite <suite>: the suite saves with TubeKit, into <out>\\with\\userdata.
1b. With --restart-suite: the same mod's restart suite, started with --saves <out>\\with\\userdata (the game started
    again on that save folder), into <out>\\restart\\userdata. With --restart-keeps-config it also gets TubeKit's config
    file as the first run left it (<out>\\with\\_stage\\BepInEx\\config\\retubed.tubekit.cfg), after every --config, so
    a setting the first run changed holds at the second start.
1c. With --missing-project and --missing-suite: that mod's suite with TubeKit but without the first mod, started with
    --saves <out>\\with\\userdata (the mod whose items the save holds is missing), into <out>\\missing.
2. tests\\saves\\plain\\build_plain.py builds the check without TubeKit (it does not reference TubeKit). Steps 2 and 3
   are left out with --skip-without, for a pair whose point is not what the game alone reads (saves-switch saves no
   vault entry, and the check without TubeKit then has nothing to read).
3. tubekit.py test --without-tubekit --mod <that check> --saves <the last save folder of 1 and 1b>: the game alone
   starts on it (the Hub restores the player from its own file), reads and loads every vault entry and inventory item,
   in <out>\\without. The check fails loudly when TubeKit is loaded after all.
4. tests\\saves\\check_saves.py reads every save folder.
--config goes to every run with TubeKit (1, 1b, 1c), such as the switch of the player's part. The exit status is 0
only when every step passes. Such as:

    python tests\\saves\\run_pair.py --retubed C:\\RETUBED --project tests\\templates\\mod --suite templates-save
        --tubekit build\\TubeKit.dll

    python tests\\saves\\run_pair.py --retubed C:\\RETUBED --project tests\\templates\\mod --suite templates-player
        --restart-suite templates-player-restart --missing-project tests\\saves\\mod --missing-suite saves-missing
        --config tests\\templates\\mod\\config --tubekit build\\TubeKit.dll --out tests\\_out\\player_pair

    python tests\\saves\\run_pair.py --retubed C:\\RETUBED --project tests\\hub\\mod --suite hub-upload
        --restart-suite hub-upload-restart --missing-project tests\\saves\\mod --missing-suite hub-missing
        --config tests\\hub\\mod\\config --tubekit build\\TubeKit.dll --out tests\\_out\\hub_pair

    python tests\\saves\\run_pair.py --retubed C:\\RETUBED --project tests\\hub\\mod --suite hub-built
        --restart-suite hub-built-restart --config tests\\hub\\mod\\config --tubekit build\\TubeKit.dll
        --out tests\\_out\\hub_built_pair

    python tests\\saves\\run_pair.py --retubed C:\\RETUBED --project tests\\saves\\mod --suite saves-switch
        --restart-suite saves-switch-restart --restart-keeps-config --skip-without --config tests\\saves\\mod\\config_switch
        --tubekit build\\TubeKit.dll --out tests\\_out\\switch_pair

    python tests\\saves\\run_pair.py --retubed C:\\RETUBED --project tests\\campaigns\\mod --suite campaigns-saves
        --config tests\\campaigns\\mod\\config --tubekit build\\TubeKit.dll --out tests\\_out\\campaigns_pair

    python tests\\saves\\run_pair.py --retubed C:\\RETUBED --project tests\\campaigns\\mod --suite campaigns-quit
        --restart-suite campaigns-quit-restart --config tests\\campaigns\\mod\\config --tubekit build\\TubeKit.dll
        --out tests\\_out\\campaigns_quit_pair
"""
import argparse
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
TOOLS = os.path.join(ROOT, "tools", "tubekit.py")


def step(title, cmd):
    print(f"==== {title}")
    print("  " + " ".join(f'"{c}"' if " " in c else c for c in cmd))
    sys.stdout.flush()
    code = subprocess.call(cmd)
    print(f"==== {title}: {'PASS' if code == 0 else 'FAIL (exit %d)' % code}")
    return code


def kit_run(py, a, project, suite, out, saves=None, also=True, more_config=()):
    """the command of a run with TubeKit"""
    cmd = [py, TOOLS, "test", "--retubed", a.retubed, "--project", project, "--suite", suite, "--out", out]
    if a.tubekit:
        cmd += ["--tubekit", a.tubekit]
    if saves:
        cmd += ["--saves", saves]
    for m in (a.also if also else []):
        cmd += ["--also", m]
    for c in list(a.config) + list(more_config):
        cmd += ["--config", c]
    return cmd


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--retubed", required=True)
    ap.add_argument("--project", required=True, help="the mod with the suite that saves")
    ap.add_argument("--suite", required=True)
    ap.add_argument("--tubekit", help="the TubeKit.dll for the runs with TubeKit (default: as tubekit.py test finds it)")
    ap.add_argument("--also", action="append", default=[])
    ap.add_argument("--config", action="append", default=[], help="a config file or folder for every run with TubeKit")
    ap.add_argument("--restart-suite", help="the same mod's suite for a second start on the first run's save folder")
    ap.add_argument("--restart-keeps-config", action="store_true",
                    help="the second start also gets TubeKit's config file as the first run left it")
    ap.add_argument("--skip-without", action="store_true", help="leave out steps 2 and 3, the run without TubeKit")
    ap.add_argument("--missing-project", help="another mod whose suite starts on the first run's save folder without the first mod")
    ap.add_argument("--missing-suite", help="that mod's suite")
    ap.add_argument("--out", default=os.path.join(ROOT, "tests", "_out", "saves_pair"))
    a = ap.parse_args(argv)
    if bool(a.missing_project) != bool(a.missing_suite):
        ap.error("--missing-project and --missing-suite go together")
    a.config = [os.path.abspath(c) for c in a.config]
    out = os.path.abspath(a.out)
    py = sys.executable
    results = []
    results.append(step("1. the suite with TubeKit", kit_run(py, a, a.project, a.suite, os.path.join(out, "with"))))
    userdata = os.path.join(out, "with", "userdata")
    if not os.path.isdir(userdata):
        print("the first run left no save folder: stopping")
        return 1
    folders = [userdata]
    last = userdata
    if a.restart_suite:
        kept = []
        if a.restart_keeps_config:
            left = os.path.join(out, "with", "_stage", "BepInEx", "config", "retubed.tubekit.cfg")
            if not os.path.isfile(left):
                print("the first run left no TubeKit config file: stopping")
                return 1
            kept = [left]
        results.append(step("1b. the game started again on that save folder, with TubeKit",
                            kit_run(py, a, a.project, a.restart_suite, os.path.join(out, "restart"), saves=userdata, more_config=kept)))
        restarted = os.path.join(out, "restart", "userdata")
        if os.path.isdir(restarted):
            folders.append(restarted)
            last = restarted
    if a.missing_project:
        results.append(step("1c. the same save folder with TubeKit, without the mod whose items it holds",
                            kit_run(py, a, a.missing_project, a.missing_suite, os.path.join(out, "missing"), saves=userdata, also=False)))
        if os.path.isdir(os.path.join(out, "missing", "userdata")):
            folders.append(os.path.join(out, "missing", "userdata"))
    if a.skip_without:
        print("==== 2. and 3. the run without TubeKit: left out (--skip-without)")
        return finish(py, out, folders, results, without=False)
    build_out = os.path.join(out, "plain_build")
    results.append(step("2. building the check without TubeKit",
                        [py, os.path.join(HERE, "plain", "build_plain.py"), "--retubed", a.retubed, "--out", build_out]))
    dll = os.path.join(build_out, "TubeKitSavesPlain", "TubeKitSavesPlain.dll")
    if results[-1] != 0 or not os.path.isfile(dll):
        return 1
    results.append(step("3. the same save folder in the game without TubeKit",
                        [py, TOOLS, "test", "--retubed", a.retubed, "--without-tubekit", "--mod", dll,
                         "--suite", "tubekit.test.saves.plain:plain", "--saves", last, "--out", os.path.join(out, "without")]))
    if os.path.isdir(os.path.join(out, "without", "userdata")):
        folders.append(os.path.join(out, "without", "userdata"))
    return finish(py, out, folders, results)


def finish(py, out, folders, results, without=True):
    """step 4, every save folder read by check_saves.py, and the verdict"""
    for i, f in enumerate(folders):
        results.append(step(f"4{'abcdef'[i]}. the save folder {os.path.relpath(f, out)} read by check_saves.py",
                            [py, os.path.join(HERE, "check_saves.py"), f]))
    ok = all(c == 0 for c in results)
    verdict = "PASS: the saves load with TubeKit and without it" if without else "PASS: the saves load with TubeKit"
    print(verdict if ok else "FAIL: see the steps above")
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
