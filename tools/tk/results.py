"""The self-test results file, <GUID>.<suite>.selftest.json, written by TubeKit in the game, format 1:

    {
      "format": 1, "kind": "tubekit-selftest", "request": "<GUID>:<suite>",
      "mod": {"guid", "name", "version", "suites": [...]}, "suite": "...",
      "tubekit": "1.2.1", "retubed": "0.2.20", "game": "v200599", "unity": "6000.3.3f1",
      "started": "<UTC time>", "ended": "<UTC time>" or null,
      "seconds": real seconds since the self-test armed, "suite_seconds": real seconds since the suite started,
      "passed": N, "failed": M,
      "exit": 0 passed, 1 failed, 3 a stage over its limit, 4 no frame for 120 s, 5 nothing ran, -1 still running,
      "end": "finished" | "stage-timeout" | "frozen" | "nothing-ran" | "quit" | "running",
      "reason": "one sentence, for any end but a clean pass",
      "stage": "the last stage", "focus_unpauses": N, "stages": [...], "plugins": ["<GUID> <version>", ...],
      "checks": [{"n", "stage", "what", "ok", "detail", "seconds" (since the previous check or the stage's start),
                  "at" (since the self-test armed)}],
      "pictures": [{"name", "file", "brightness" (0 to 255)}],
      "complete": true                 the last member: false while the run goes on, true once it ended
    }

The file is written whole each time (a .tmp file moved over the old one). A file without "complete": true is a run
that was still going, or a game stopped from outside. The runner reads the file, not the game's exit code."""
import json
import os

FORMAT = 1
EXIT_NAMES = {0: "passed", 1: "failed", 3: "a stage took too long", 4: "the game froze", 5: "nothing ran"}


class Results:
    def __init__(self, data, path):
        self.data = data
        self.path = path

    def __getitem__(self, k):
        return self.data.get(k)

    @property
    def complete(self):
        return self.data.get("complete") is True

    @property
    def checks(self):
        return [c for c in self.data.get("checks") or [] if isinstance(c, dict)]

    @property
    def failed_checks(self):
        return [c for c in self.checks if not c.get("ok")]

    @property
    def passed(self):
        """every check passed, there was at least one, and the run ended normally"""
        return (self.complete and self.data.get("exit") == 0 and self.data.get("end") == "finished"
                and not self.failed_checks and len(self.checks) > 0)

    def verdict(self):
        """(passed, one sentence)"""
        d = self.data
        n_ok = sum(1 for c in self.checks if c.get("ok"))
        n_bad = len(self.failed_checks)
        if not self.complete:
            return False, (f"the self-test did not end (stage '{d.get('stage')}', {n_ok} passed and {n_bad} failed "
                           "so far)")
        if self.passed:
            return True, f"{n_ok} passed"
        if d.get("end") == "finished" and not self.checks:
            return False, "the suite recorded no check"
        why = d.get("reason") or EXIT_NAMES.get(d.get("exit"), f"exit {d.get('exit')}")
        return False, f"{n_ok} passed, {n_bad} failed ({d.get('end')}: {why})"


class ResultsError(Exception):
    pass


def read(path):
    """the results at path -> Results. Raises ResultsError when the file is missing, not JSON, or not ours"""
    try:
        with open(path, encoding="utf-8-sig") as f:
            text = f.read()
    except FileNotFoundError:
        raise ResultsError("no results file")
    except OSError as e:
        raise ResultsError(f"the results file cannot be read ({e.strerror or e})")
    try:
        data = json.loads(text)
    except ValueError:
        raise ResultsError("the results file is cut off or damaged")
    if not isinstance(data, dict) or data.get("kind") != "tubekit-selftest":
        raise ResultsError("the file is not a TubeKit self-test result")
    fmt = data.get("format")
    if not isinstance(fmt, int) or fmt < 1:
        raise ResultsError("the results file has no format number")
    if fmt > FORMAT:
        raise ResultsError(f"the results file is format {fmt}, newer than these tools read ({FORMAT}). Update TubeKit.")
    return Results(data, path)


def file_name(guid, suite):
    """the results file's name, as TubeKit makes it (characters a file name cannot hold become underscores)"""
    def stem(s):
        return "".join("_" if c in '<>:"/\\|?*' or ord(c) < 32 else c for c in s) or "_"
    return f"{stem(guid)}.{stem(suite)}.selftest.json"


def describe(res, limit=40):
    """lines for a person: the failed checks, then the summary"""
    lines = []
    for c in res.failed_checks[:limit]:
        lines.append(f"  FAIL {c.get('what')}: {c.get('detail')}" + (f"  [stage {c.get('stage')}]" if c.get("stage") else ""))
    more = len(res.failed_checks) - limit
    if more > 0:
        lines.append(f"  ... and {more} more failed checks in {os.path.basename(res.path)}")
    n_ok = sum(1 for c in res.checks if c.get("ok"))
    lines.append(f"self-test {res['request']}: {n_ok} passed, {len(res.failed_checks)} failed")
    return lines
