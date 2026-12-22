"""A stand-in for the game in the runner's tests. It reads the self-test switches the runner passes and behaves as
FAKE_GAME_MODE says:

  pass         writes a complete results file with two passed checks, then exits 0
  fail         writes a complete results file with one failed check, then exits 1
  hang         writes nothing and never ends (the runner's time limit must end it)
  hang-child   starts a child process that never ends, then hangs too (both must end)
  done-hang    writes a complete passing results file, then never ends (the runner must end it after its grace)
  done-hang-child  the same, with a child process that never ends either
  partial      writes a results file that is not complete (a run cut off), then exits
  early        exits at once with nothing written, and no BepInEx log (the loader did not run)
  no-tubekit   writes a BepInEx log without TubeKit in it, then exits
  damaged      writes half a results file, then exits
  list         (with -tubekit-content-list) writes a complete content.json, then exits
  list-cut     (with -tubekit-content-list) writes a content.json that is not finished, then exits
  list-no-sounds  as list, but lists no sounds even when -tubekit-content-sounds asks (an older TubeKit)

It also writes its arguments to <out>\\fake_args.json and its process id to <out>\\fake_pid.txt."""
import json
import os
import subprocess
import sys
import time


def arg(args, name):
    return args[args.index(name) + 1] if name in args and args.index(name) + 1 < len(args) else None


def results(request, checks, complete=True, end="finished"):
    guid, suite = request.rsplit(":", 1)
    failed = sum(1 for c in checks if not c[1])
    return {
        "format": 1, "kind": "tubekit-selftest", "request": request,
        "mod": {"guid": guid, "name": "Fake", "version": "1.0.0", "suites": [suite]}, "suite": suite,
        "tubekit": "1.0.0", "retubed": "0.2.14", "game": "v200596", "unity": "6000.3.3f1",
        "started": "2026-12-15T00:00:00Z", "ended": "2026-12-15T00:01:00Z" if complete else None,
        "seconds": 60.0, "suite_seconds": 50.0, "passed": len(checks) - failed, "failed": failed,
        "exit": (1 if failed else 0) if complete else -1, "end": end if complete else "running",
        "reason": f"{failed} check(s) failed" if failed else "", "stage": "main", "focus_unpauses": 0,
        "stages": [suite, "main"], "plugins": [],
        "checks": [{"n": i + 1, "stage": "main", "what": w, "ok": ok, "detail": "fake", "seconds": 0.1, "at": 1.0 + i}
                   for i, (w, ok) in enumerate(checks)],
        "pictures": [], "complete": complete,
    }


def main():
    args = sys.argv[1:]
    mode = os.environ.get("FAKE_GAME_MODE", "pass")
    listing = arg(args, "-tubekit-content-list")
    request = arg(args, "-tubekit-selftest") or "content:listing"
    out = arg(args, "-tubekit-selftest-out") or listing
    preloader = arg(args, "--doorstop-target-assembly")
    bep = os.path.dirname(os.path.dirname(preloader)) if preloader else None
    os.makedirs(out, exist_ok=True)
    with open(os.path.join(out, "fake_args.json"), "w", encoding="utf-8") as f:
        json.dump(args, f)
    with open(os.path.join(out, "fake_pid.txt"), "w", encoding="utf-8") as f:
        f.write(str(os.getpid()))
    guid, suite = request.rsplit(":", 1)
    path = os.path.join(out, f"{guid}.{suite}.selftest.json")

    def log(text):
        with open(os.path.join(bep, "LogOutput.log"), "a", encoding="utf-8") as f:
            f.write(text + "\n")

    def write(data):
        with open(path + ".tmp", "w", encoding="utf-8") as f:
            json.dump(data, f)
        os.replace(path + ".tmp", path)

    if mode != "early":
        log("[Info   :   BepInEx] Loading [TubeKit 1.0.0]" if mode != "no-tubekit" else "[Info   :   BepInEx] Chainloader ready")
        if mode != "no-tubekit":
            log(f"[Info   :   TubeKit] self-test armed: {request}")
    if listing:
        data = {"format": 1, "kind": "tubekit-content", "tubekit": "1.0.0", "retubed": "0.2.14", "game": "v200596",
                "unity": "6000.3.3f1", "written": "2026-12-16T00:00:00Z",
                "kinds": {"items": [{"id": "extref://footlong.base/Item/Laser_Nstar", "name": "Laser_Nstar", "source": "game"},
                                    {"id": "extref://yourname.mymod/Item/Light", "name": "Light", "source": "mod: My Mod"}],
                          "vendo-folders": [{"id": "extref://footlong.base/Folder/Tools", "name": "Tools", "source": "game", "parent": ""}],
                          "sound-classes": [{"id": "tail:OutsideForest", "name": "OutsideForest (tail class)", "source": "game"}],
                          "calibers": [{"id": "extref://footlong.base/RoundType/9x19mm", "name": "9x19mm", "source": "game",
                                        "rounds": []}]},
                "types": [{"type": "Footlong.Content.ItemDef", "count": 2}],
                "problems": ["extref://footlong.base/Item/X: names no caliber"], "complete": mode != "list-cut"}
        if "-tubekit-content-sounds" in args and mode != "list-no-sounds":
            # TubeKit 1.0.0 or newer lists the game's sounds when asked (a made-up one here)
            data["kinds"]["sounds"] = [{"id": "event:/Example/Shot", "name": "Shot", "source": "game", "seconds": 0.4,
                                        "loops": False, "placed": True}]
        with open(os.path.join(out, "content.json"), "w", encoding="utf-8") as f:
            json.dump(data, f)
        return 0
    if mode == "pass":
        write(results(request, [("first", True), ("second", True)]))
        return 0
    if mode == "fail":
        write(results(request, [("first", True), ("second", False)]))
        return 1
    if mode in ("hang", "hang-child"):
        if mode == "hang-child":
            child = subprocess.Popen([sys.executable, "-c", "import time\nwhile True: time.sleep(1)"])
            with open(os.path.join(out, "fake_child_pid.txt"), "w", encoding="utf-8") as f:
                f.write(str(child.pid))
        while True:
            time.sleep(1)
    if mode in ("done-hang", "done-hang-child"):
        if mode == "done-hang-child":
            child = subprocess.Popen([sys.executable, "-c", "import time\nwhile True: time.sleep(1)"])
            with open(os.path.join(out, "fake_child_pid.txt"), "w", encoding="utf-8") as f:
                f.write(str(child.pid))
        write(results(request, [("first", True)]))
        while True:
            time.sleep(1)
    if mode == "partial":
        write(results(request, [("first", True)], complete=False))
        return 0
    if mode == "damaged":
        with open(path, "w", encoding="utf-8") as f:
            f.write(json.dumps(results(request, [("first", True)]))[:80])
        return 0
    return 0


if __name__ == "__main__":
    sys.exit(main())
