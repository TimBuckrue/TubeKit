"""Starts RETUBED's game the way RETUBED's Play does, without RETUBED's mod setup: the test runner stages its own
private BepInEx folder and names it on the command line. Runs on RETUBED's own Python:

    <RETUBED>\\app\\python\\python.exe -E -s gamestart.py --retubed <RETUBED> [--sound] [--opening] -- <game arguments>

It updates recomp_player.json with the folder's paths as Play does, gives the sound key reader what it needs when
--sound is given, then hands over to the game folder's launch.py with --desktop (no headset), --no-sound unless
--sound, and --hub unless --opening. launch.py starts the game and returns its exit code."""
import os
import runpy
import sys


def main(argv):
    # this file's folder holds TubeKit's own modules: none of them may stand in for one of RETUBED's
    here = os.path.normcase(os.path.dirname(os.path.abspath(__file__)))
    sys.path[:] = [p for p in sys.path if os.path.normcase(os.path.abspath(p or ".")) != here]
    extra = []
    if "--" in argv:
        i = argv.index("--")
        argv, extra = argv[:i], argv[i + 1:]
    if "--retubed" not in argv or argv.index("--retubed") + 1 >= len(argv):
        print("gamestart.py: give --retubed <RETUBED folder>")
        return 2
    root = os.path.abspath(argv[argv.index("--retubed") + 1])
    sound, opening = "--sound" in argv, "--opening" in argv
    game = os.path.join(root, "recompdata", "game")
    launch = os.path.join(game, "launch.py")
    if not os.path.isfile(launch):
        print(f"The game is not set up in {root}: no {launch}.")
        return 20
    release = os.path.join(root, "app", "converter", "recomp", "release")
    if os.path.isfile(os.path.join(release, "rl_play.py")):
        sys.path.insert(0, release)
        try:
            import json
            import rl_play
            rl_play.fix_player_json(game)
            if sound:
                with open(os.path.join(game, "recomp_player.json"), encoding="utf-8") as f:
                    rl_play.install_hdog(json.load(f)["container"])
        except Exception as e:  # noqa: BLE001  (the game may still start: launch.py says what it misses)
            print(f"gamestart.py: RETUBED's start helpers failed ({e.__class__.__name__}: {e})")
    args = ["--desktop"] + ([] if sound else ["--no-sound"]) + ([] if opening else ["--hub"]) + ["--"] + extra
    sys.argv = [launch] + args
    try:
        runpy.run_path(launch, run_name="__main__")
    except SystemExit as e:
        return e.code if isinstance(e.code, int) else (0 if e.code is None else 1)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
