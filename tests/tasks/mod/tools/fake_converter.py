"""A made-up converter for TubeKit's Tasks tests, offline and in the game. Standard library only.

    fake_converter.py [--mode MODE] [--seconds N] [--format F] [--producer V] [--log NAME] --out <folder> --parent-pid <pid>

With --log it also writes its own log file of that name into --out, as a real converter does (for PythonRun.KeepLog).
It writes a few files into --out, then manifest.json last, the way a real converter does, and talks to TubeKit with
protocol lines that start with the tag in TUBEKIT_TAG ("@@TK " by default). Modes:
    ok          stages over --seconds, then done (exit 0)
    fail        a "fail" line, exit 1
    exit3       exit code 3 with no fail line (the mod's ExitMessages names it)
    exit4       exit code 4 with no fail line and no message for it
    raise       an exception the script does not catch (tk_run.py reports it)
    nomanifest  finishes without a manifest (the cache check fails)
    grandchild  starts a child Python that sleeps, prints its pid, then sleeps itself (for the stop test)
    sleep       sleeps --seconds and writes nothing
"""
import argparse
import json
import os
import subprocess
import sys
import time

TAG = os.environ.get("TUBEKIT_TAG") or "@@TK "


def say(verb, text=""):
    print(f"{TAG}{verb} {text}".rstrip(), flush=True)


def write(out, rel, data):
    p = os.path.join(out, rel.replace("/", os.sep))
    os.makedirs(os.path.dirname(p), exist_ok=True)
    with open(p, "wb") as f:
        f.write(data)
    return rel, len(data)


def manifest(out, files, fmt, producer):
    m = {"format": fmt, "extractor": producer, "complete": True, "total_bytes": sum(s for _, s in files),
         "files": {rel: {"size": size} for rel, size in files}}
    tmp = os.path.join(out, "manifest.json.tmp")
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump(m, f, indent=1)
    os.replace(tmp, os.path.join(out, "manifest.json"))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--mode", default="ok")
    ap.add_argument("--seconds", type=float, default=1.0)
    ap.add_argument("--format", type=int, default=1)
    ap.add_argument("--producer", default="1.0.0")
    ap.add_argument("--out")
    ap.add_argument("--parent-pid", type=int, default=0)
    ap.add_argument("--log")
    a = ap.parse_args()
    print(f"fake converter: mode {a.mode}, out {a.out}, parent {a.parent_pid}", flush=True)
    if a.out and a.log:
        os.makedirs(a.out, exist_ok=True)
        with open(os.path.join(a.out, a.log), "w", encoding="utf-8") as f:
            f.write(f"fake converter's own log: mode {a.mode}\n")
    m = a.mode
    if m == "sleep":
        time.sleep(a.seconds)
        return 0
    if m == "grandchild":
        child = subprocess.Popen([sys.executable, "-c", "import time; time.sleep(120)"])
        print(f"grandchild {child.pid}", flush=True)
        say("say", f"grandchild {child.pid}")
        time.sleep(120)
        return 0
    if m == "raise":
        print("about to fail on purpose", flush=True)
        raise ValueError("boom on purpose")
    if m == "fail":
        print("detail line before the failure", flush=True)
        say("fail", "the made-up source was not found")
        return 1
    if m == "exit3":
        print("detail line for exit 3", flush=True)
        return 3
    if m == "exit4":
        for i in range(20):
            print(f"detail line {i}", flush=True)
        return 4
    files = []
    say("say", "Found the made-up source.")
    stages = [("reading", 0, 40), ("writing", 40, 90), ("checking", 90, 100)]
    each = max(a.seconds, 0.0) / len(stages)
    for i, (name, lo, hi) in enumerate(stages):
        say("stage", f"{lo} {hi} {each:.2f} {name}")
        steps = max(1, int(each / 0.2))
        for k in range(steps):
            time.sleep(each / steps)
        if a.out:
            files.append(write(a.out, f"data/part{i}.bin", bytes([i]) * (100 + i)))
        print(f"stage {name} finished", flush=True)
    if a.out:
        files.append(write(a.out, "info.json", b'{"made": "by the fake converter"}'))
    say("warn", "This is a made-up warning, for the test.")
    if a.out and m != "nomanifest":
        manifest(a.out, files, a.format, a.producer)
    say("done", f"{a.seconds:.1f}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
